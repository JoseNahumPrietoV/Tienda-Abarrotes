using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace SistemaTienda
{
    public enum DbConnectionState
    {
        Master,
        Failover,
        Disconnected
    }

    public class DatabaseConfig
    {
        public string ConnectionString { get; set; } = "mongodb://172.22.0.1:27017/?directConnection=true";
        public string Name { get; set; } = "licoreria_db";
        public int TimeoutSeconds { get; set; } = 5;
    }

    /// <summary>
    /// Transacción multi-documento de MongoDB (requiere replica set).
    /// Reemplaza a la transacción de MySQL; las operaciones que hacían los triggers
    /// (stock, auditoría) se ejecutan dentro de la misma transacción.
    /// </summary>
    public class TransaccionScope : IDisposable
    {
        private readonly DatabaseManager _db;
        private bool _terminada;

        public IClientSessionHandle Session { get; }

        internal TransaccionScope(DatabaseManager db, IClientSessionHandle session)
        {
            _db = db;
            Session = session;
            Session.StartTransaction();
        }

        public void Insert(string coleccion, BsonDocument doc) =>
            _db.Col(coleccion).InsertOne(Session, Mql.RedondearImportes(doc));

        public long Update(string coleccion, string filtro, string cambios, params object[] args) =>
            _db.Col(coleccion).UpdateOne(Session, Mql.Doc(filtro, args), Mql.Doc(cambios, args)).ModifiedCount;

        public long UpdateMany(string coleccion, string filtro, string cambios, params object[] args) =>
            _db.Col(coleccion).UpdateMany(Session, Mql.Doc(filtro, args), Mql.Doc(cambios, args)).ModifiedCount;

        public long Delete(string coleccion, string filtro, params object[] args) =>
            _db.Col(coleccion).DeleteMany(Session, Mql.Doc(filtro, args)).DeletedCount;

        public BsonDocument FindOne(string coleccion, string filtro, params object[] args) =>
            _db.Col(coleccion).Find(Session, Mql.Doc(filtro, args)).FirstOrDefault();

        public int SiguienteId(string coleccion) => _db.SiguienteId(coleccion, Session);

        public void Auditar(string accion, string tabla, object registroId, string anterior, string nuevo, int? empleadoId = null) =>
            _db.RegistrarAuditoria(empleadoId ?? SesionActual.IdEmpleado, accion, tabla,
                registroId?.ToString(), anterior, nuevo, null, Session);

        public void Commit()
        {
            Session.CommitTransaction();
            _terminada = true;
        }

        public void Rollback()
        {
            if (!_terminada && Session.IsInTransaction) Session.AbortTransaction();
            _terminada = true;
        }

        public void Dispose()
        {
            try { Rollback(); } catch { }
            Session.Dispose();
        }
    }

    /// <summary>
    /// Acceso a MongoDB. Conserva la interfaz pública que usaban las ventanas
    /// (estado de conexión, auditoría, transacciones) y agrega helpers para
    /// consultas que devuelven DataTable, de modo que los DataGrid no cambian.
    /// </summary>
    public class DatabaseManager
    {
        private static readonly object _initLock = new object();
        private static DatabaseConfig _config;
        private static MongoClient _client;
        private static IMongoDatabase _database;
        private static DbConnectionState _estado = DbConnectionState.Disconnected;

        public event Action<DbConnectionState> OnConnectionStateChanged;

        public DbConnectionState CurrentState => _estado;

        public DatabaseManager()
        {
            lock (_initLock)
            {
                if (_client != null) return;
                _config = CargarConfiguracion();
                var settings = MongoClientSettings.FromConnectionString(_config.ConnectionString);
                settings.ServerSelectionTimeout = TimeSpan.FromSeconds(_config.TimeoutSeconds);
                settings.ConnectTimeout = TimeSpan.FromSeconds(_config.TimeoutSeconds);
                _client = new MongoClient(settings);
                _database = _client.GetDatabase(_config.Name);
            }
        }

        private static DatabaseConfig CargarConfiguracion()
        {
            string ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
            if (!File.Exists(ruta))
                throw new FileNotFoundException(
                    "appsettings.json no encontrado. Copia appsettings.example.json a appsettings.json.", ruta);
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(ruta));
                var el = doc.RootElement.GetProperty("Database");
                var cfg = new DatabaseConfig();
                if (el.TryGetProperty("ConnectionString", out var cs)) cfg.ConnectionString = cs.GetString();
                if (el.TryGetProperty("Name", out var n)) cfg.Name = n.GetString();
                if (el.TryGetProperty("TimeoutSeconds", out var t)) cfg.TimeoutSeconds = t.GetInt32();
                return cfg;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Error al cargar appsettings.json: {ex.Message}", ex);
            }
        }

        private void SetState(DbConnectionState nuevo)
        {
            if (_estado == nuevo) return;
            _estado = nuevo;
            try { OnConnectionStateChanged?.Invoke(nuevo); } catch { }
        }

        // ============================================================
        // CONEXIÓN
        // ============================================================

        public IMongoCollection<BsonDocument> Col(string nombre) => _database.GetCollection<BsonDocument>(nombre);

        public bool TestConnection()
        {
            try
            {
                _database.RunCommand<BsonDocument>(new BsonDocument("ping", 1));
                SetState(DbConnectionState.Master);
                return true;
            }
            catch
            {
                SetState(DbConnectionState.Disconnected);
                return false;
            }
        }

        public string TestConnections()
        {
            try
            {
                var info = _database.RunCommand<BsonDocument>(new BsonDocument("buildInfo", 1));
                return $"✅ MongoDB {info["version"]}: conectado a {_config.Name}\n";
            }
            catch (Exception ex)
            {
                return $"❌ MongoDB ({_config.ConnectionString}): {ex.Message}\n";
            }
        }

        public string TestConnectionDetailed() =>
            TestConnection() ? $"✅ Conectado a MongoDB ({_config.Name})" : "❌ Sin conexión a MongoDB";

        public string GetConnectionInfo() => _estado switch
        {
            DbConnectionState.Master => $"✓ Conectado a MongoDB ({_config.Name})",
            DbConnectionState.Failover => "⚠ Conexión degradada",
            _ => "✗ Sin conexión a la base de datos"
        };

        public void ForceReconnect() => TestConnection();

        /// <summary>Envuelve cualquier operación para actualizar el indicador de conexión.</summary>
        private T Ejecutar<T>(Func<T> op)
        {
            try
            {
                var r = op();
                SetState(DbConnectionState.Master);
                return r;
            }
            catch (TimeoutException ex)
            {
                SetState(DbConnectionState.Disconnected);
                throw new InvalidOperationException(
                    "No se pudo conectar a MongoDB.\n\nVerifica que el contenedor esté activo " +
                    "(scripts\\mongo-podman.ps1).\n\n" + ex.Message, ex);
            }
        }

        // ============================================================
        // CONSULTAS
        // ============================================================

        public List<BsonDocument> FindDocs(string coleccion, string filtro = "{}", string orden = null,
            int limite = 0, params object[] args) =>
            Ejecutar(() =>
            {
                var f = Col(coleccion).Find(Mql.Doc(filtro, args));
                if (orden != null) f = f.Sort(Mql.Doc(orden));
                if (limite > 0) f = f.Limit(limite);
                return f.ToList();
            });

        public DataTable Find(string coleccion, string filtro = "{}", string orden = null, int limite = 0,
            params object[] args) =>
            ToDataTable(FindDocs(coleccion, filtro, orden, limite, args));

        public BsonDocument FindOne(string coleccion, string filtro, params object[] args) =>
            Ejecutar(() => Col(coleccion).Find(Mql.Doc(filtro, args)).FirstOrDefault());

        public long Count(string coleccion, string filtro = "{}", params object[] args) =>
            Ejecutar(() => Col(coleccion).CountDocuments(Mql.Doc(filtro, args)));

        /// <summary>
        /// Ejecuta un pipeline de agregación escrito en JSON (sintaxis mongosh).
        /// Los parámetros se referencian como @0, @1, ... y se serializan de forma segura.
        /// </summary>
        public List<BsonDocument> AggregateDocs(string coleccion, string pipeline, params object[] args) =>
            Ejecutar(() =>
            {
                var etapas = Mql.Array(pipeline, args).Select(e => e.AsBsonDocument).ToList();
                return Col(coleccion).Aggregate<BsonDocument>(etapas).ToList();
            });

        public DataTable Aggregate(string coleccion, string pipeline, params object[] args) =>
            ToDataTable(AggregateDocs(coleccion, pipeline, args));

        /// <summary>Primer valor del primer documento de una agregación (equivale a ExecuteScalar).</summary>
        public object Scalar(string coleccion, string pipeline, params object[] args)
        {
            var doc = AggregateDocs(coleccion, pipeline, args).FirstOrDefault();
            if (doc == null) return null;
            var el = doc.Elements.FirstOrDefault(e => e.Name != "_id");
            return el.Name == null ? null : ToNet(el.Value);
        }

        // ============================================================
        // ESCRITURA
        // ============================================================

        public void Insert(string coleccion, BsonDocument doc) =>
            Ejecutar(() => { Col(coleccion).InsertOne(Mql.RedondearImportes(doc)); return 0; });

        public long Update(string coleccion, string filtro, string cambios, params object[] args) =>
            Ejecutar(() => Col(coleccion).UpdateOne(Mql.Doc(filtro, args), Mql.Doc(cambios, args)).ModifiedCount);

        public long UpdateMany(string coleccion, string filtro, string cambios, params object[] args) =>
            Ejecutar(() => Col(coleccion).UpdateMany(Mql.Doc(filtro, args), Mql.Doc(cambios, args)).ModifiedCount);

        public long Delete(string coleccion, string filtro, params object[] args) =>
            Ejecutar(() => Col(coleccion).DeleteMany(Mql.Doc(filtro, args)).DeletedCount);

        /// <summary>Reemplazo de AUTO_INCREMENT: contador atómico en la colección "contadores".</summary>
        public int SiguienteId(string coleccion, IClientSessionHandle session = null)
        {
            var filtro = new BsonDocument("_id", coleccion);
            var update = new BsonDocument("$inc", new BsonDocument("seq", 1));
            var opciones = new FindOneAndUpdateOptions<BsonDocument>
            {
                IsUpsert = true,
                ReturnDocument = ReturnDocument.After
            };
            var col = Col("contadores");
            var doc = session == null
                ? Ejecutar(() => col.FindOneAndUpdate(filtro, update, opciones))
                : col.FindOneAndUpdate(session, filtro, update, opciones);
            return doc["seq"].ToInt32();
        }

        public TransaccionScope AbrirTransaccion() =>
            Ejecutar(() => new TransaccionScope(this, _client.StartSession()));

        // ============================================================
        // AUDITORÍA (reemplaza a los triggers trg_*_insert / trg_*_update)
        // ============================================================

        public void RegistrarAuditoria(
            int empleadoId,
            string accion,
            string tablaAfectada,
            string registroAfectadoId,
            string valorAnterior,
            string valorNuevo,
            string ipAddress = null,
            IClientSessionHandle session = null)
        {
            try
            {
                string usuario = "SYSTEM";
                if (empleadoId > 0)
                {
                    var filtro = new BsonDocument("_id", empleadoId);
                    var emp = session == null
                        ? Col("empleado").Find(filtro).FirstOrDefault()
                        : Col("empleado").Find(session, filtro).FirstOrDefault();
                    if (emp != null && emp.Contains("usuario")) usuario = emp["usuario"].AsString;
                }

                int id = SiguienteId("auditoria", session);
                var doc = new BsonDocument
                {
                    { "_id", id },
                    { "id_auditoria", id },
                    { "fecha_hora", Mql.Ahora },
                    { "usuario_id", empleadoId },
                    { "usuario", usuario },
                    { "accion", accion },
                    { "tabla_afectada", (BsonValue)tablaAfectada ?? BsonNull.Value },
                    { "registro_afectado_id", (BsonValue)registroAfectadoId ?? BsonNull.Value },
                    { "valor_anterior", (BsonValue)valorAnterior ?? BsonNull.Value },
                    { "valor_nuevo", (BsonValue)valorNuevo ?? BsonNull.Value },
                    { "ip_address", ipAddress ?? "127.0.0.1" }
                };
                if (session == null) Col("auditoria").InsertOne(doc);
                else Col("auditoria").InsertOne(session, doc);
            }
            catch (Exception ex)
            {
                if (session != null) throw;
                System.Diagnostics.Debug.WriteLine($"[Auditoria] {ex.Message}");
            }
        }

        /// <summary>Auditoría con el empleado de la sesión actual (lo que hacía @empleado_actual_id).</summary>
        public void Auditar(string accion, string tabla, object registroId, string anterior, string nuevo) =>
            RegistrarAuditoria(SesionActual.IdEmpleado, accion, tabla, registroId?.ToString(), anterior, nuevo);

        // ============================================================
        // CONVERSIÓN BSON -> DataTable
        // ============================================================

        public static object ToNet(BsonValue v)
        {
            if (v == null || v.IsBsonNull || v.IsBsonUndefined) return DBNull.Value;
            switch (v.BsonType)
            {
                case BsonType.Decimal128: return (decimal)v.AsDecimal128;
                case BsonType.Double: return Convert.ToDecimal(v.AsDouble);
                case BsonType.Int32: return v.AsInt32;
                case BsonType.Int64: return v.AsInt64;
                case BsonType.Boolean: return v.AsBoolean;
                case BsonType.String: return v.AsString;
                case BsonType.DateTime: return Mql.ALocal(v.ToUniversalTime());
                case BsonType.ObjectId: return v.AsObjectId.ToString();
                case BsonType.Array:
                    return string.Join(", ", v.AsBsonArray.Select(x => ToNet(x)?.ToString()));
                default: return v.ToString();
            }
        }

        private static Type TipoNet(BsonType t) => t switch
        {
            BsonType.Decimal128 or BsonType.Double => typeof(decimal),
            BsonType.Int32 => typeof(int),
            BsonType.Int64 => typeof(long),
            BsonType.Boolean => typeof(bool),
            BsonType.DateTime => typeof(DateTime),
            _ => typeof(string)
        };

        private static Type Combinar(Type a, Type b)
        {
            if (a == null) return b;
            if (b == null || a == b) return a;
            var numericos = new[] { typeof(int), typeof(long), typeof(decimal) };
            if (numericos.Contains(a) && numericos.Contains(b))
                return Array.IndexOf(numericos, a) > Array.IndexOf(numericos, b) ? a : b;
            return typeof(object);
        }

        /// <summary>
        /// Convierte documentos a DataTable (los DataGrid y el código existente trabajan con DataTable).
        /// _id se omite: cada documento conserva su columna de llave original.
        /// </summary>
        public static DataTable ToDataTable(IEnumerable<BsonDocument> docs, params string[] columnas)
        {
            var lista = docs.ToList();
            var tipos = new Dictionary<string, Type>();
            var orden = new List<string>(columnas);
            foreach (var c in columnas) tipos[c] = null;

            foreach (var d in lista)
                foreach (var el in d.Elements)
                {
                    if (el.Name == "_id") continue;
                    if (!tipos.ContainsKey(el.Name)) { tipos[el.Name] = null; orden.Add(el.Name); }
                    if (!el.Value.IsBsonNull)
                        tipos[el.Name] = Combinar(tipos[el.Name], TipoNet(el.Value.BsonType));
                }

            var dt = new DataTable();
            foreach (var c in orden) dt.Columns.Add(c, tipos[c] ?? typeof(object));

            foreach (var d in lista)
            {
                var row = dt.NewRow();
                foreach (var c in orden)
                {
                    if (!d.TryGetValue(c, out var v)) continue;
                    object valor = ToNet(v);
                    var tipo = dt.Columns[c].DataType;
                    if (valor != DBNull.Value && tipo != typeof(object) && valor.GetType() != tipo)
                        valor = Convert.ChangeType(valor, tipo);
                    row[c] = valor;
                }
                dt.Rows.Add(row);
            }
            return dt;
        }
    }

    /// <summary>
    /// Helpers para escribir consultas MQL como texto con parámetros (@0, @1, ...),
    /// al estilo de los comandos SQL parametrizados que usaba la aplicación.
    /// </summary>
    public static class Mql
    {
        private static readonly Regex Parametro = new Regex(@"@(\d+)", RegexOptions.Compiled);
        private static readonly JsonWriterSettings Shell = new JsonWriterSettings { OutputMode = JsonOutputMode.Shell };

        /// <summary>
        /// MySQL guardaba DATETIME sin zona horaria. Para conservar ese comportamiento,
        /// las fechas se guardan con la hora local "tal cual", marcada como UTC.
        /// </summary>
        public static DateTime Ahora => DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Utc);
        public static DateTime Hoy => DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Utc);
        public static DateTime AFecha(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
        public static DateTime ALocal(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Unspecified);

        /// <summary>
        /// Redondea un importe a 2 decimales, como hacía MySQL al guardar en columnas DECIMAL(x,2)
        /// (redondeo "half away from zero"). Decimal128 guarda el valor exacto, así que sin esto
        /// un total = subtotal * 1.16 quedaría con 4 decimales (649.6000) y las sumas acumularían centavos.
        /// </summary>
        public static decimal Dinero(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Aplica la escala de las columnas DECIMAL originales a un documento antes de insertarlo:
        /// 2 decimales para importes, precios y márgenes; 1 decimal para temperatura_* (DECIMAL(4,1)).
        /// </summary>
        public static BsonDocument RedondearImportes(BsonDocument doc)
        {
            foreach (var el in doc.Elements.ToList())
            {
                if (el.Value.IsDecimal128)
                {
                    int escala = el.Name.StartsWith("temperatura_") ? 1 : 2;
                    doc[el.Name] = new BsonDecimal128(Math.Round((decimal)el.Value.AsDecimal128, escala, MidpointRounding.AwayFromZero));
                }
                else if (el.Value.IsBsonDocument)
                    RedondearImportes(el.Value.AsBsonDocument);
            }
            return doc;
        }

        public static BsonValue Valor(object o)
        {
            switch (o)
            {
                case null: return BsonNull.Value;
                case DBNull _: return BsonNull.Value;
                case BsonValue b: return b;
                case DateTime d: return new BsonDateTime(AFecha(d));
                case decimal m: return new BsonDecimal128(Dinero(m));
                case double db: return new BsonDecimal128(Dinero(Convert.ToDecimal(db)));
                case float f: return new BsonDecimal128(Dinero(Convert.ToDecimal(f)));
                case short s: return new BsonInt32(s);
                case byte by: return new BsonInt32(by);
                case string str: return new BsonString(str);
                case IEnumerable e:
                    var arr = new BsonArray();
                    foreach (var x in e) arr.Add(Valor(x));
                    return arr;
                default: return BsonValue.Create(o);
            }
        }

        private static string Sustituir(string json, object[] args)
        {
            if (args == null || args.Length == 0) return json;
            return Parametro.Replace(json, m =>
            {
                int i = int.Parse(m.Groups[1].Value);
                // { "v" : <valor> }  ->  <valor>
                string s = new BsonDocument("v", Valor(args[i])).ToJson(Shell);
                const string prefijo = "{ \"v\" : ";
                return s.Substring(prefijo.Length, s.Length - prefijo.Length - 2);
            });
        }

        public static BsonDocument Doc(string json, params object[] args) =>
            BsonDocument.Parse(Sustituir(json ?? "{}", args));

        public static BsonArray Array(string json, params object[] args) =>
            BsonSerializer.Deserialize<BsonArray>(Sustituir(json, args));

        /// <summary>Escapa texto para usarlo dentro de $regex (equivale a LIKE '%texto%').</summary>
        public static string Like(string texto) => Regex.Escape(texto ?? "");
    }
}

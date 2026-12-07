using System;
using System.Data;
using System.IO;
using System.Text.Json;
using MySqlConnector;

namespace SistemaTienda
{
    public enum DbConnectionState
    {
        Master,
        Failover,
        Disconnected
    }

    public class DbServerConfig
    {
        public string Server { get; set; }
        public string Port { get; set; } = "3306";
        public string Database { get; set; }
        public string User { get; set; }
        public string Password { get; set; }
        public string Description { get; set; }

        public string BuildConnectionString(int timeoutSeconds)
        {
            return $"Server={Server};Port={Port};Database={Database};" +
                   $"Uid={User};Pwd={Password};" +
                   $"Allow User Variables=true;" +
                   $"Connection Timeout={timeoutSeconds};" +
                   $"Default Command Timeout=30;" +
                   $"Pooling=true;";
        }
    }

    public class DatabaseConfig
    {
        public DbServerConfig Primary { get; set; }
        public DbServerConfig Failover { get; set; }
        public int ConnectionTimeout { get; set; } = 5;
        public int RetryIntervalSeconds { get; set; } = 30;
        public bool AllowWritesOnFailover { get; set; } = false;
    }

    public class TransaccionScope : IDisposable
    {
        private MySqlConnection _conn;
        private MySqlTransaction _trans;
        private bool _disposed;

        public TransaccionScope(MySqlConnection conn, MySqlTransaction trans)
        {
            _conn = conn;
            _trans = trans;
        }

        public MySqlCommand CrearComando()
        {
            var cmd = _conn.CreateCommand();
            cmd.Transaction = _trans;
            return cmd;
        }

        public void Commit()
        {
            _trans?.Commit();
            _disposed = true;
        }

        public void Rollback()
        {
            _trans?.Rollback();
            _disposed = true;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _trans?.Rollback();
            }
            _trans?.Dispose();
            _conn?.Dispose();
        }
    }

    /// <summary>
    /// Gestor de conexiones con failover automático y detección de rol maestro/esclavo.
    /// </summary>
    public class DatabaseManager
    {
        private DatabaseConfig _config;
        private DbConnectionState _currentState = DbConnectionState.Disconnected;
        private DateTime _lastPrimaryAttempt = DateTime.MinValue;
        private readonly object _stateLock = new object();

        /// <summary>
        /// Evento para actualizar indicador visual cuando cambia el estado.
        /// </summary>
        public event Action<DbConnectionState> OnConnectionStateChanged;

        public DbConnectionState CurrentState
        {
            get { lock (_stateLock) return _currentState; }
        }

        /// <summary>
        /// Constructor - carga la configuración desde appsettings.json
        /// </summary>
        public DatabaseManager()
        {
            CargarConfiguracion();
        }

        private void CargarConfiguracion()
        {
            try
            {
                string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
                if (!File.Exists(configPath))
                    throw new FileNotFoundException("appsettings.json no encontrado", configPath);

                string json = File.ReadAllText(configPath);
                var doc = JsonDocument.Parse(json);
                var dbElement = doc.RootElement.GetProperty("Database");

                _config = new DatabaseConfig
                {
                    ConnectionTimeout = dbElement.TryGetProperty("ConnectionTimeout", out var ct) ? ct.GetInt32() : 5,
                    RetryIntervalSeconds = dbElement.TryGetProperty("RetryIntervalSeconds", out var ri) ? ri.GetInt32() : 30,
                    AllowWritesOnFailover = dbElement.TryGetProperty("AllowWritesOnFailover", out var aw) && aw.GetBoolean(),
                    Primary = ParseServer(dbElement.GetProperty("Primary")),
                    Failover = dbElement.TryGetProperty("Failover", out var fo) ? ParseServer(fo) : null
                };
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Error al cargar appsettings.json: {ex.Message}", ex);
            }
        }

        private DbServerConfig ParseServer(JsonElement el)
        {
            return new DbServerConfig
            {
                Server = el.GetProperty("Server").GetString(),
                Port = el.TryGetProperty("Port", out var p) ? p.GetString() : "3306",
                Database = el.GetProperty("Database").GetString(),
                User = el.GetProperty("User").GetString(),
                Password = el.GetProperty("Password").GetString(),
                Description = el.TryGetProperty("Description", out var d) ? d.GetString() : ""
            };
        }

        private void SetState(DbConnectionState newState)
        {
            lock (_stateLock)
            {
                if (_currentState != newState)
                {
                    _currentState = newState;
                    try { OnConnectionStateChanged?.Invoke(newState); } catch { }
                }
            }
        }

        /// <summary>
        /// Abre una conexión seleccionando el mejor servidor disponible.
        /// </summary>
        private MySqlConnection OpenConnection(out bool isMaster)
        {
            if (_config == null)
                throw new InvalidOperationException("DatabaseManager no inicializado.");

            isMaster = false;
            Exception primaryException = null;
            Exception failoverException = null;

            bool tryPrimary = true;
            lock (_stateLock)
            {
                if (_currentState == DbConnectionState.Failover)
                {
                    var elapsed = (DateTime.Now - _lastPrimaryAttempt).TotalSeconds;
                    tryPrimary = elapsed >= _config.RetryIntervalSeconds;
                }
            }

            if (tryPrimary)
            {
                try
                {
                    _lastPrimaryAttempt = DateTime.Now;
                    var conn = new MySqlConnection(_config.Primary.BuildConnectionString(_config.ConnectionTimeout));
                    conn.Open();
                    isMaster = CheckIsMaster(conn);
                    SetState(isMaster ? DbConnectionState.Master : DbConnectionState.Failover);
                    SetEmpleadoActual(conn);
                    return conn;
                }
                catch (Exception ex)
                {
                    primaryException = ex;
                    System.Diagnostics.Debug.WriteLine($"[DB] Primario falló: {ex.Message}");
                }
            }

            if (_config.Failover != null)
            {
                try
                {
                    var conn = new MySqlConnection(_config.Failover.BuildConnectionString(_config.ConnectionTimeout));
                    conn.Open();
                    isMaster = CheckIsMaster(conn);
                    SetState(isMaster ? DbConnectionState.Master : DbConnectionState.Failover);
                    SetEmpleadoActual(conn);
                    return conn;
                }
                catch (Exception ex)
                {
                    failoverException = ex;
                    System.Diagnostics.Debug.WriteLine($"[DB] Failover falló: {ex.Message}");
                }
            }

            SetState(DbConnectionState.Disconnected);
            string mensaje = "No se pudo conectar a ninguna base de datos.\n\n";
            if (primaryException != null)
                mensaje += $"• Primario ({_config.Primary.Server}): {primaryException.Message}\n";
            if (failoverException != null)
                mensaje += $"• Respaldo ({_config.Failover?.Server}): {failoverException.Message}\n";
            mensaje += "\nVerifica tu red y que al menos un servidor MySQL esté activo.";
            throw new InvalidOperationException(mensaje);
        }

        private bool CheckIsMaster(MySqlConnection conn)
        {
            try
            {
                using (var cmd = new MySqlCommand("SELECT @@read_only", conn))
                {
                    object result = cmd.ExecuteScalar();
                    bool readOnly = Convert.ToInt32(result) == 1;
                    return !readOnly;
                }
            }
            catch
            {
                return true;
            }
        }

        private void SetEmpleadoActual(MySqlConnection conn)
        {
            try
            {
                if (SesionActual.IdEmpleado > 0)
                {
                    using (var cmd = new MySqlCommand(
                        $"SET @empleado_actual_id = {SesionActual.IdEmpleado}", conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }

        private bool IsWriteOperation(string sql)
        {
            if (string.IsNullOrWhiteSpace(sql)) return false;
            string trimmed = sql.TrimStart().ToUpperInvariant();
            return trimmed.StartsWith("INSERT")
                || trimmed.StartsWith("UPDATE")
                || trimmed.StartsWith("DELETE")
                || trimmed.StartsWith("REPLACE")
                || trimmed.StartsWith("CREATE")
                || trimmed.StartsWith("DROP")
                || trimmed.StartsWith("ALTER")
                || trimmed.StartsWith("TRUNCATE");
        }

        // ========================================
        // MÉTODOS PÚBLICOS PRINCIPALES
        // ========================================

        public bool TestConnection()
        {
            try
            {
                using (var conn = OpenConnection(out _))
                {
                    return conn.State == ConnectionState.Open;
                }
            }
            catch
            {
                return false;
            }
        }
        public string TestConnections()
        {
            string resultado = "";

            // Probar Primary
            try
            {
                var conn = new MySqlConnection(_config.Primary.BuildConnectionString(_config.ConnectionTimeout));
                conn.Open();
                resultado += $"✅ Primary: Conectado a {_config.Primary.Server}\n";
                conn.Close();
            }
            catch (Exception ex)
            {
                resultado += $"❌ Primary ({_config.Primary.Server}): {ex.Message}\n";
            }

            

            return resultado;
        }

        public string TestConnectionDetailed()
        {
            try
            {
                using (var conn = OpenConnection(out bool isMaster))
                {
                    return $"✅ Conectado a: {(isMaster ? "MAESTRO" : "ESCLAVO")} - {conn.ServerVersion}";
                }
            }
            catch (Exception ex)
            {
                return $"❌ Error: {ex.Message}";
            }
        }

        public int ExecuteNonQuery(string sql, params MySqlParameter[] parameters)
        {
            using (var conn = OpenConnection(out bool isMaster))
            {
                if (IsWriteOperation(sql) && !isMaster && !_config.AllowWritesOnFailover)
                {
                    throw new InvalidOperationException(
                        "⚠️ OPERACIÓN BLOQUEADA\n\n" +
                        "Estás conectado a una base de datos en modo solo-lectura (esclavo).\n" +
                        "No se pueden registrar ventas, compras ni cambios en este momento.\n\n" +
                        "Espera a que el servidor principal vuelva a estar disponible.");
                }

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                        cmd.Parameters.AddRange(parameters);
                    return cmd.ExecuteNonQuery();
                }
            }
        }

        public object ExecuteScalar(string sql, params MySqlParameter[] parameters)
        {
            using (var conn = OpenConnection(out bool isMaster))
            {
                if (IsWriteOperation(sql) && !isMaster && !_config.AllowWritesOnFailover)
                {
                    throw new InvalidOperationException(
                        "Operación de escritura bloqueada en servidor esclavo.");
                }

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                        cmd.Parameters.AddRange(parameters);
                    return cmd.ExecuteScalar();
                }
            }
        }

        public DataTable ExecuteQuery(string sql, params MySqlParameter[] parameters)
        {
            using (var conn = OpenConnection(out bool _))
            {
                var dt = new DataTable();
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                        cmd.Parameters.AddRange(parameters);
                    using (var adapter = new MySqlDataAdapter(cmd))
                        adapter.Fill(dt);
                }
                return dt;
            }
        }

        public long GetLastInsertId()
        {
            object result = ExecuteScalar("SELECT LAST_INSERT_ID()");
            return result != null ? Convert.ToInt64(result) : 0;
        }

        public TransaccionScope AbrirTransaccion()
        {
            var conn = OpenConnection(out bool isMaster);
            var trans = conn.BeginTransaction();
            return new TransaccionScope(conn, trans);
        }

        // ========================================
        // MÉTODO DE AUDITORÍA
        // ========================================

        public void RegistrarAuditoria(
            int empleadoId,
            string accion,
            string tablaAfectada,
            string registroAfectadoId,
            string valorAnterior,
            string valorNuevo,
            string ipAddress = null)
        {
            try
            {
                string usuario = "SYSTEM";
                if (empleadoId > 0)
                {
                    object u = ExecuteScalar(
                        "SELECT usuario FROM empleado WHERE id_empleado = @id",
                        new MySqlParameter("@id", empleadoId));
                    if (u != null && u != DBNull.Value)
                        usuario = u.ToString();
                }

                ExecuteNonQuery(
                    @"INSERT INTO auditoria
                        (fecha_hora, usuario_id, usuario, accion, tabla_afectada,
                         registro_afectado_id, valor_anterior, valor_nuevo, ip_address)
                      VALUES
                        (NOW(), @emp, @usr, @acc, @tabla, @reg, @va, @vn, @ip)",
                    new MySqlParameter("@emp", empleadoId),
                    new MySqlParameter("@usr", usuario),
                    new MySqlParameter("@acc", accion),
                    new MySqlParameter("@tabla", (object)tablaAfectada ?? DBNull.Value),
                    new MySqlParameter("@reg", (object)registroAfectadoId ?? DBNull.Value),
                    new MySqlParameter("@va", (object)valorAnterior ?? DBNull.Value),
                    new MySqlParameter("@vn", (object)valorNuevo ?? DBNull.Value),
                    new MySqlParameter("@ip", ipAddress ?? "127.0.0.1"));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Auditoria] {ex.Message}");
            }
        }

        // ========================================
        // MÉTODOS DE INFO Y UTILIDADES
        // ========================================

        public string GetConnectionInfo()
        {
            lock (_stateLock)
            {
                if (_config == null) return "Sin inicializar";
                switch (_currentState)
                {
                    case DbConnectionState.Master:
                        return $"✓ Conectado al maestro ({_config.Primary.Server})";
                    case DbConnectionState.Failover:
                        return $"⚠ En respaldo ({_config.Failover?.Server}) — solo lectura";
                    case DbConnectionState.Disconnected:
                        return "✗ Sin conexión a la base de datos";
                    default:
                        return "Desconocido";
                }
            }
        }

        public void ForceReconnect()
        {
            lock (_stateLock)
            {
                _lastPrimaryAttempt = DateTime.MinValue;
            }
        }
    }
}
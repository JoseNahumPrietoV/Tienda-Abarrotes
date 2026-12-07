# Tienda de abarrotes

Sistema de punto de venta de escritorio (WPF, .NET 8) para una tienda de abarrotes / licorería:
ventas, compras, inventario, mermas, devoluciones, corte de caja, cuentas por pagar, empleados,
auditoría y reportes. La base de datos es **MongoDB** (migrada desde MySQL).

---

## Descargar la versión lista para usar

Para **solo usar** el sistema (sin instalar nada ni compilar):

1. Descarga `TiendaAbarrotes-<versión>-win-x64.zip` de la página de
   **[Releases](https://github.com/JoseNahumPrietoV/Tienda-Abarrotes/releases/latest)**.
2. Descomprímelo y abre `TiendaAbarrotes.exe` (Windows 10/11 de 64 bits; no requiere .NET).
   Si aparece *"Windows protegió su PC"*: **Más información → Ejecutar de todas formas**.
3. Inicia sesión con los usuarios de demostración de la tabla del [paso 4](#4-iniciar-sesión).

La app se conecta a la base de datos en el servidor. Por seguridad, el servidor **solo acepta conexiones
desde redes autorizadas**; si aparece *"No se pudo conectar a MongoDB"*, pide que agreguen tu IP pública
(la ves en <https://checkip.amazonaws.com>).

Para trabajar con el código o correrlo todo en tu equipo, sigue la guía de abajo.

---

## Cómo usar la plataforma (paso a paso)

### 1. Requisitos (una sola vez)

En **Windows 10/11** instala:

| Programa | Para qué | Cómo instalarlo |
|---|---|---|
| Git | Clonar el repositorio | `winget install Git.Git` |
| .NET 8 SDK | Compilar y ejecutar la app | `winget install Microsoft.DotNet.SDK.8` |
| Python 3 | Generar los datos de demostración | `winget install Python.Python.3.13` |
| Podman Desktop **o** Docker Desktop | Correr MongoDB en un contenedor | `winget install RedHat.Podman-Desktop` o `winget install Docker.DockerDesktop` |

> Después de instalar, **cierra y vuelve a abrir la terminal** para que reconozca los comandos nuevos.

Si usas **Podman** por primera vez, crea e inicia su máquina virtual:

```powershell
podman machine init
podman machine start
```

Si usas **Docker Desktop**, solo ábrelo y espera a que diga *Engine running*.

### 2. Descargar el proyecto

```powershell
git clone https://github.com/JoseNahumPrietoV/Tienda-Abarrotes.git
cd Tienda-Abarrotes
```

### 3. Arrancar todo con un comando

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\iniciar.ps1
```

El script hace, en orden:

1. Verifica que estén .NET 8, Python 3 y Podman/Docker.
2. Levanta MongoDB 8 en el contenedor `tienda-mongo` (puerto `27017`).
3. Si la base está vacía, carga los **datos de demostración** (30 o más registros en cada colección: 120 productos,
   120 ventas, 30 empleados, 36 órdenes de compra, cuentas por pagar, mermas, lotes, cortes, etc.).
4. Crea `appsettings.json` apuntando a ese MongoDB.
5. Compila y abre la aplicación (la primera vez tarda un poco porque descarga paquetes).

La primera ventana muestra el estado de la conexión (`✅ MongoDB 8.0: conectado a licoreria_db`); acepta y verás el login.

### 4. Iniciar sesión

| Usuario | Contraseña | Rol | Qué puede hacer |
|---|---|---|---|
| `admin` | `Admin123!` | Administrador | Todo el sistema |
| `encargado` | `Encargado123!` | Encargado | Ventas, corte de caja, devoluciones, mermas, reportes |
| `cajero` | `Cajero123!` | Cajero | Ventas y corte de caja |
| `almacen` | `Almacen123!` | Almacenista | Inventario, compras, proveedores, categorías, mermas, cuentas, reportes |

> Son datos **ficticios** generados por `scripts/seed/generar_demo.py`.

### 5. Recorrido sugerido para probar

1. **Dashboard** (`admin`): ventas del día, stock bajo, lotes por caducar, cuentas pendientes y alertas.
2. **Ventas** (`cajero`):
   1. Escribe parte del nombre de un producto en el buscador (p. ej. `Tequila`) o escanea/escribe su código.
   2. Agrega productos al carrito y ajusta cantidades con `+` / `−`.
   3. Elige método de pago; si es efectivo, escribe con cuánto paga el cliente.
   4. Elige la identificación verificada y pulsa **Finalizar venta** → confirma → se muestra el ticket.
   5. El stock del producto baja automáticamente.
3. **Devoluciones** (`encargado` desde el menú, o `cajero` desde el botón *Devolución* de la pantalla de Ventas):
   1. Escribe el folio de la venta (lo muestra el ticket o *Reportes → Ventas*) y búscala.
   2. Elige **Reembolso** (marca los productos) o **Cancelación** (toda la venta), motivo y método.
   3. Si entraste como **cajero**, la app pide autorización: escribe el **id de empleado `2`** (encargado) y la
      contraseña `Encargado123!`.
   4. El stock se restaura y la operación queda en auditoría.
4. **Corte de caja** (`cajero`): muestra las ventas y devoluciones de tu turno; escribe el efectivo contado y guarda.
5. **Compras** (`almacen`): crea una orden, márcala como *Procesado* y luego *Recibido* confirmando cantidades;
   el stock sube y, si fue a crédito, aparece en **Cuentas por pagar**.
6. **Reportes** (`admin` / `encargado`): ventas y compras por rango de fechas, stock bajo, top productos,
   devoluciones, mermas y cortes (doble clic en un corte pendiente para aprobarlo).
7. **Auditoría** (`admin`): todas las operaciones anteriores quedan registradas aquí.

### 6. Comandos útiles

| Quiero… | Comando |
|---|---|
| Volver a abrir la app (con los datos actuales) | `powershell -ExecutionPolicy Bypass -File .\scripts\iniciar.ps1` |
| Borrar todo y recargar los datos de demo | `powershell -ExecutionPolicy Bypass -File .\scripts\iniciar.ps1 -Reiniciar` |
| Preparar todo sin abrir la app | `powershell -ExecutionPolicy Bypass -File .\scripts\iniciar.ps1 -SinAbrir` |
| Abrir solo la app (MongoDB ya arriba) | `dotnet run` |
| Detener MongoDB | `podman stop tienda-mongo` (o `docker stop tienda-mongo`) |
| Borrar MongoDB y sus datos | `powershell -ExecutionPolicy Bypass -File .\scripts\mongo-podman.ps1 -Recrear` |
| Cargar un dump real de MySQL | `powershell -ExecutionPolicy Bypass -File .\scripts\migrar-datos.ps1 -Dump C:\ruta\dump.sql` |

### 7. Solución de problemas

| Síntoma | Solución |
|---|---|
| *"la ejecución de scripts está deshabilitada"* | Ejecuta los scripts con `powershell -ExecutionPolicy Bypass -File ...` como en los ejemplos. |
| *"Falta el .NET 8 SDK"* o *"No se encontró Python 3"* justo después de instalarlos | Cierra y vuelve a abrir la terminal. |
| *"No se encontró Podman ni Docker"* | Instala uno de los dos (paso 1). |
| Podman: *"Cannot connect to Podman"* | `podman machine start` |
| Docker: *"error during connect"* | Abre Docker Desktop y espera a que el motor arranque. |
| El puerto `27017` está ocupado | Ya tienes otro MongoDB corriendo: detenlo o usa `.\scripts\mongo-podman.ps1 -Puerto 27018` y cambia el puerto en `appsettings.json`. |
| La app dice *"No se pudo conectar a MongoDB"* | Verifica que el contenedor esté arriba (`podman ps` / `docker ps`) y la cadena en `appsettings.json`. |
| No puedo iniciar sesión | Recarga la demo con `iniciar.ps1 -Reiniciar` y usa los usuarios de la tabla del paso 4. |

---

## Configuración

`appsettings.json` (no se versiona; se crea a partir de `appsettings.example.json`):

```json
{
  "Database": {
    "ConnectionString": "mongodb://localhost:27017/?directConnection=true",
    "Name": "licoreria_db",
    "TimeoutSeconds": 5
  }
}
```

`iniciar.ps1` lo genera solo. Si Podman está conectado por SSH a otro equipo (p. ej. una VM con Linux),
detecta la IP de ese equipo y la usa en lugar de `localhost`.

## Base de datos (MongoDB en Podman / Docker)

```powershell
.\scripts\mongo-podman.ps1
```

Crea el contenedor `tienda-mongo` (MongoDB 8.0, replica set `rs0` de un nodo, volumen `tienda_mongo_data`).
El replica set es necesario para las transacciones. Usa Podman si está instalado y, si no, Docker.

## Datos

| Origen | Comando | Notas |
|---|---|---|
| Demostración | `.\scripts\migrar-datos.ps1 -Demo` | Datos ficticios con fechas relativas a hoy (hay ventas "de hoy", cuentas por vencer, lotes por caducar). |
| Dump de MySQL | `.\scripts\migrar-datos.ps1 -Dump C:\ruta\dump.sql` | El dump no se versiona (contiene datos personales). |

Ambos importan cada colección (`mongoimport --drop`), crean índices, contadores (reemplazo de
`AUTO_INCREMENT`) y las vistas `v_*`, y comparan los conteos contra MongoDB.

| MySQL | MongoDB |
|---|---|
| tabla | colección con el mismo nombre |
| PK simple | `_id` (se conserva también la columna original) |
| PK compuesta (`detalle_*`) | `_id` automático + índice único |
| `AUTO_INCREMENT` | colección `contadores` (`findOneAndUpdate` + `$inc`) |
| `DECIMAL` | `Decimal128` (redondeado a la escala original al guardar) |
| `DATETIME` / `DATE` | `Date` (hora local de la tienda) |
| `TINYINT(1)` | `bool` |
| vistas `v_*` | vistas de MongoDB (`db.createView`) |
| triggers / procedimientos | lógica en la aplicación (C#), dentro de transacciones |

## Capa de datos (para desarrolladores)

La aplicación usa `MongoDB.Driver`. `DatabaseManager` expone helpers que devuelven `DataTable`
(los `DataGrid` no cambiaron) y consultas MQL parametrizadas con `@0`, `@1`, …:

```csharp
var dt = db.Find("producto", "{ estatus: 'Activo' }", "{ nombre: 1 }");
var resumen = db.Aggregate("venta", "[ { $match: { fecha_hora: { $gte: @0, $lt: @1 } } }, ... ]", desde, hasta);

using var t = db.AbrirTransaccion();
int folio = t.SiguienteId("venta");                   // reemplaza AUTO_INCREMENT
t.Insert("venta", doc);
t.Update("producto", "{ _id: @0 }", "{ $inc: { stock_actual: @1 } }", codigo, -cantidad);
t.Commit();
```

Los triggers de MySQL (movimientos de stock y auditoría) se ejecutan en el código dentro de la misma transacción.

## Despliegue en servidor (EC2 Ubuntu + Podman) y Release

### Servidor de base de datos

En el servidor (Linux con Podman), copia `scripts/ec2/` y ejecuta:

```bash
bash instalar-mongo.sh <ip-publica-del-servidor>
```

| Qué hace | Detalle |
|---|---|
| Contenedor | `tienda-mongo` con Podman **sin root**, volumen `tienda_mongo_data`, `--restart=always` y *linger* para que arranque con el servidor |
| Seguridad | Autenticación (keyFile + usuarios) y **TLS obligatorio** (CA propia + certificado del servidor) |
| Usuarios | `tienda_admin` (root) y `tienda_app` (`readWrite` solo en `licoreria_db`); contraseñas aleatorias en `~/tienda-mongo/credenciales.env` (permisos 600) |
| Recursos | Límite de 1 GB de RAM y caché de 0.5 GB para no competir con otros servicios |
| Aislamiento | No toca otros contenedores, usuarios ni servicios. Se puede ejecutar varias veces (es idempotente) |

Cargar datos (genera los JSON en tu equipo con `scripts/seed/generar_demo.py` o `scripts/migracion/sql_a_json.py`,
súbelos junto con `scripts/migracion/inicializar.js` y ejecuta):

```bash
bash cargar-datos.sh <carpeta-json> <inicializar.js>
```

En el **Security Group** de AWS abre el puerto `27017/TCP` **solo para las IPs autorizadas**.

### Paquete de Release

```powershell
.\scripts\publicar.ps1 -Version 1.0.0 -ConnectionString "mongodb://tienda_app:<contraseña>@<ip>:27017/licoreria_db?authSource=licoreria_db&directConnection=true&tls=true&tlsInsecure=true"
```

Genera `dist\TiendaAbarrotes-<versión>-win-x64.zip` con el `.exe` autocontenido, `appsettings.json` y `LEEME.txt`.
`dist/` está en `.gitignore`: la cadena de conexión solo viaja dentro del `.zip`. Súbelo a un Release con:

```powershell
gh release create v1.0.0 dist\TiendaAbarrotes-1.0.0-win-x64.zip --title "v1.0.0" --notes "..."
```

> La app de escritorio se conecta directo a MongoDB, así que las credenciales de `tienda_app` van dentro del
> paquete. Por eso el servidor solo tiene datos de demostración, el usuario solo tiene permisos sobre
> `licoreria_db` y el puerto está restringido por IP. Para un producto público habría que poner una API entre
> la app y la base de datos.

# Tienda de abarrotes

Sistema de punto de venta de escritorio (WPF, .NET 8) para una tienda de abarrotes / licorería:
ventas, compras, inventario, mermas, devoluciones, corte de caja, cuentas por pagar, empleados,
auditoría y reportes.

## Configuración

1. Levanta MongoDB y migra los datos (ver secciones siguientes).
2. Copia `appsettings.example.json` a `appsettings.json` y ajusta la cadena de conexión si es necesario.
   `appsettings.json` está en `.gitignore` y **no debe subirse al repositorio**.
3. Abre `tiendaabarrotes.sln` en Visual Studio o ejecuta `dotnet run`.

## Base de datos (MongoDB en Podman)

```powershell
.\scripts\mongo-podman.ps1
```

Crea el contenedor `tienda-mongo` (MongoDB 8.0, replica set `rs0` de un nodo, volumen
`tienda_mongo_data`). Como Podman en Windows usa la conexión SSH al host Linux, el puerto
queda en `172.22.0.1:27017`:

```
mongodb://172.22.0.1:27017/?directConnection=true
```

## Migración de datos MySQL → MongoDB

```powershell
.\scripts\migrar-datos.ps1 -Dump C:\ruta\Dump20261120.sql
```

Convierte el dump a JSON, importa cada tabla como colección (`mongoimport --drop`), crea
índices, contadores (reemplazo de `AUTO_INCREMENT`) y vistas `v_*`, y compara el número de
registros del dump contra MongoDB. El dump no se versiona (contiene datos personales).

| MySQL | MongoDB |
|---|---|
| tabla | colección con el mismo nombre |
| PK simple | `_id` (se conserva también la columna original) |
| PK compuesta (`detalle_*`) | `_id` automático + índice único |
| `AUTO_INCREMENT` | colección `contadores` (`findOneAndUpdate` + `$inc`) |
| `DECIMAL` | `Decimal128` |
| `DATETIME` / `DATE` | `Date` (hora local de la tienda) |
| `TINYINT(1)` | `bool` |
| vistas `v_*` | vistas de MongoDB (`db.createView`) |
| triggers / procedimientos | lógica en la aplicación (C#) |

## Capa de datos (MongoDB)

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

Los triggers de MySQL (movimientos de stock y auditoría) ahora se ejecutan en el código dentro
de la misma transacción.

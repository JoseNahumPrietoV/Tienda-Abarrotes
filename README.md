# Tienda de abarrotes

Sistema de punto de venta de escritorio (WPF, .NET 8) para una tienda de abarrotes / licorería:
ventas, compras, inventario, mermas, devoluciones, corte de caja, cuentas por pagar, empleados,
auditoría y reportes.

## Configuración

1. Copia `appsettings.example.json` a `appsettings.json` y coloca tus credenciales.
   `appsettings.json` está en `.gitignore` y **no debe subirse al repositorio**.
2. Abre `tiendaabarrotes.sln` en Visual Studio o ejecuta `dotnet run`.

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

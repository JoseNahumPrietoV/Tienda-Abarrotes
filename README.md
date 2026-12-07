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

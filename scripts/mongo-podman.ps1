<#
.SYNOPSIS
  Levanta MongoDB en Podman para la tienda de abarrotes.

.DESCRIPTION
  Crea (o reinicia) el contenedor "tienda-mongo" con MongoDB 8 como replica set
  de un solo nodo (rs0). El replica set es necesario para usar transacciones,
  que reemplazan a las transacciones y triggers de MySQL (stock, auditoría).

  Podman en Windows se conecta por SSH al Podman de Linux (conexión "linux"),
  por eso:
    - los datos usan un volumen con nombre (no rutas C:\)
    - el puerto se publica en el host Linux: 172.22.0.1:27017

.EXAMPLE
  .\scripts\mongo-podman.ps1
  .\scripts\mongo-podman.ps1 -Recrear   # borra contenedor y volumen
#>
param(
    [string]$Nombre  = "tienda-mongo",
    [string]$Volumen = "tienda_mongo_data",
    [int]$Puerto     = 27017,
    [string]$Imagen  = "docker.io/library/mongo:8.0",
    [switch]$Recrear
)

$ErrorActionPreference = "Stop"

if ($Recrear) {
    podman rm -f $Nombre 2>$null | Out-Null
    podman volume rm $Volumen 2>$null | Out-Null
}

$existe = podman ps -a --filter "name=^$Nombre$" --format "{{.Names}}"
if ($existe -eq $Nombre) {
    Write-Host "El contenedor $Nombre ya existe, iniciándolo..."
    podman start $Nombre | Out-Null
} else {
    Write-Host "Creando contenedor $Nombre ($Imagen)..."
    podman run -d --name $Nombre `
        -p "${Puerto}:27017" `
        -v "${Volumen}:/data/db" `
        $Imagen --replSet rs0 --bind_ip_all | Out-Null
}

# Esperar a que mongod responda
Write-Host "Esperando a MongoDB..."
for ($i = 0; $i -lt 30; $i++) {
    podman exec $Nombre mongosh --quiet --eval "db.adminCommand('ping').ok" 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) { break }
    Start-Sleep -Seconds 1
}

# Inicializar el replica set solo la primera vez
$init = "try { rs.status().ok } catch (e) { rs.initiate({_id:'rs0', members:[{_id:0, host:'localhost:27017'}]}).ok }"
podman exec $Nombre mongosh --quiet --eval $init | Out-Null

for ($i = 0; $i -lt 30; $i++) {
    $primario = podman exec $Nombre mongosh --quiet --eval "db.hello().isWritablePrimary"
    if ($primario -eq "true") { break }
    Start-Sleep -Seconds 1
}

podman exec $Nombre mongosh --quiet --eval "const s=rs.status(); print('replica set: ' + s.set + ' | estado: ' + s.members[0].stateStr + ' | versión: ' + db.version())"
Write-Host ""
Write-Host "Cadena de conexión desde Windows:"
Write-Host "  mongodb://172.22.0.1:${Puerto}/?directConnection=true"

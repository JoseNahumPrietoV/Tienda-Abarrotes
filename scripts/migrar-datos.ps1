<#
.SYNOPSIS
  Migra los datos del dump de MySQL (licoreria_db) a MongoDB en Podman.

.DESCRIPTION
  1. Convierte el dump a JSON (scripts/migracion/sql_a_json.py, solo biblioteca estándar).
  2. Copia los JSON al contenedor e importa cada colección con mongoimport (--drop).
  3. Ejecuta scripts/migracion/inicializar.js: índices, contadores y vistas.
  4. Compara el número de registros del dump contra los documentos en MongoDB.

  El contenedor debe estar arriba: .\scripts\mongo-podman.ps1

.EXAMPLE
  .\scripts\migrar-datos.ps1 -Dump C:\Users\daniel\Desktop\Shared\NoSQL\Dump20261120.sql
#>
param(
    [Parameter(Mandatory = $true)][string]$Dump,
    [string]$Contenedor = "tienda-mongo",
    [string]$BaseDatos  = "licoreria_db"
)

$ErrorActionPreference = "Stop"
$raiz   = Split-Path -Parent $PSScriptRoot
$salida = Join-Path ([IO.Path]::GetTempPath()) "tienda-mongo-json"
if (Test-Path $salida) { Remove-Item -Recurse -Force $salida }

Write-Host "1) Convirtiendo dump a JSON..."
python -I (Join-Path $PSScriptRoot "migracion\sql_a_json.py") $Dump $salida
if ($LASTEXITCODE -ne 0) { throw "Falló la conversión del dump" }

Write-Host "`n2) Importando colecciones en $BaseDatos..."
podman exec $Contenedor rm -rf /tmp/migracion | Out-Null
podman cp $salida "${Contenedor}:/tmp/migracion"
podman cp (Join-Path $PSScriptRoot "migracion\inicializar.js") "${Contenedor}:/tmp/inicializar.js"

$resumen = Get-Content (Join-Path $salida "_resumen.json") -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($p in $resumen.PSObject.Properties) {
    $col = $p.Name
    if ($p.Value -gt 0) {
        podman exec $Contenedor mongoimport --quiet --db $BaseDatos --collection $col --drop --file "/tmp/migracion/$col.json"
        if ($LASTEXITCODE -ne 0) { throw "Falló la importación de $col" }
    } else {
        # Tabla vacía: se crea la colección para que exista
        podman exec $Contenedor mongosh $BaseDatos --quiet --eval "db.getCollection('$col').drop(); db.createCollection('$col')" | Out-Null
    }
    Write-Host ("   {0,-28} {1,6}" -f $col, $p.Value)
}

Write-Host "`n3) Índices, contadores y vistas..."
podman exec $Contenedor mongosh $BaseDatos --quiet /tmp/inicializar.js

Write-Host "`n4) Verificación MySQL (dump) vs MongoDB:"
$errores = 0
foreach ($p in $resumen.PSObject.Properties) {
    $mongo = [int](podman exec $Contenedor mongosh $BaseDatos --quiet --eval "db.getCollection('$($p.Name)').countDocuments()")
    $ok = $mongo -eq [int]$p.Value
    if (-not $ok) { $errores++ }
    Write-Host ("   {0,-28} dump={1,6}  mongo={2,6}  {3}" -f $p.Name, $p.Value, $mongo, $(if ($ok) { "OK" } else { "DIFERENTE" }))
}
podman exec $Contenedor rm -rf /tmp/migracion /tmp/inicializar.js | Out-Null

if ($errores -gt 0) { throw "$errores colecciones no coinciden" }
Write-Host "`nMigración completada sin diferencias."

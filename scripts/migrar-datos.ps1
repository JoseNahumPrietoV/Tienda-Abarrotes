<#
.SYNOPSIS
  Carga los datos de licoreria_db en MongoDB: desde un dump de MySQL o con datos de demostración.

.DESCRIPTION
  1. Genera los JSON:
       -Dump <archivo.sql>  convierte un dump de MySQL (scripts/migracion/sql_a_json.py)
       -Demo                genera datos ficticios de prueba (scripts/seed/generar_demo.py)
  2. Copia los JSON al contenedor e importa cada colección con mongoimport (--drop).
  3. Ejecuta scripts/migracion/inicializar.js: índices, contadores y vistas.
  4. Compara el número de registros generados contra los documentos en MongoDB.

  El contenedor debe estar arriba: .\scripts\mongo-podman.ps1
  Funciona con Podman o Docker (se detecta automáticamente).

.EXAMPLE
  .\scripts\migrar-datos.ps1 -Demo
  .\scripts\migrar-datos.ps1 -Dump C:\ruta\Dump20261120.sql
#>
[CmdletBinding(DefaultParameterSetName = "Demo")]
param(
    [Parameter(Mandatory = $true, ParameterSetName = "Dump")][string]$Dump,
    [Parameter(ParameterSetName = "Demo")][switch]$Demo,
    [string]$Contenedor = "tienda-mongo",
    [string]$BaseDatos  = "licoreria_db"
)

$ErrorActionPreference = "Stop"
. "$PSScriptRoot\comun.ps1"
$motor  = Get-MotorContenedores
$python = Get-Python
$salida = Join-Path ([IO.Path]::GetTempPath()) "tienda-mongo-json"
if (Test-Path $salida) { Remove-Item -Recurse -Force $salida }

if ($PSCmdlet.ParameterSetName -eq "Dump") {
    Write-Host "1) Convirtiendo dump a JSON..."
    & $python -I (Join-Path $PSScriptRoot "migracion\sql_a_json.py") $Dump $salida
} else {
    Write-Host "1) Generando datos de demostración..."
    & $python -I (Join-Path $PSScriptRoot "seed\generar_demo.py") $salida
}
if ($LASTEXITCODE -ne 0) { throw "Falló la generación de los JSON" }

Write-Host "`n2) Importando colecciones en $BaseDatos ($motor)..."
& $motor exec $Contenedor rm -rf /tmp/migracion | Out-Null
& $motor cp $salida "${Contenedor}:/tmp/migracion"
& $motor cp (Join-Path $PSScriptRoot "migracion\inicializar.js") "${Contenedor}:/tmp/inicializar.js"
if ($LASTEXITCODE -ne 0) { throw "No se pudieron copiar los archivos al contenedor $Contenedor. ¿Está arriba? (.\scripts\mongo-podman.ps1)" }

$resumen = Get-Content (Join-Path $salida "_resumen.json") -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($p in $resumen.PSObject.Properties) {
    $col = $p.Name
    if ($p.Value -gt 0) {
        & $motor exec $Contenedor mongoimport --quiet --db $BaseDatos --collection $col --drop --file "/tmp/migracion/$col.json"
        if ($LASTEXITCODE -ne 0) { throw "Falló la importación de $col" }
    } else {
        # Tabla vacía: se crea la colección para que exista
        & $motor exec $Contenedor mongosh $BaseDatos --quiet --eval "db.getCollection('$col').drop(); db.createCollection('$col')" | Out-Null
    }
    Write-Host ("   {0,-28} {1,6}" -f $col, $p.Value)
}

Write-Host "`n3) Índices, contadores y vistas..."
& $motor exec $Contenedor mongosh $BaseDatos --quiet /tmp/inicializar.js

Write-Host "`n4) Verificación origen vs MongoDB:"
$errores = 0
foreach ($p in $resumen.PSObject.Properties) {
    $mongo = [int](& $motor exec $Contenedor mongosh $BaseDatos --quiet --eval "db.getCollection('$($p.Name)').countDocuments()")
    $ok = $mongo -eq [int]$p.Value
    if (-not $ok) { $errores++ }
    Write-Host ("   {0,-28} origen={1,6}  mongo={2,6}  {3}" -f $p.Name, $p.Value, $mongo, $(if ($ok) { "OK" } else { "DIFERENTE" }))
}
& $motor exec $Contenedor rm -rf /tmp/migracion /tmp/inicializar.js | Out-Null

if ($errores -gt 0) { throw "$errores colecciones no coinciden" }
Write-Host "`nCarga completada sin diferencias."

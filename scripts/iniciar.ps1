<#
.SYNOPSIS
  Arranca todo para probar la tienda: MongoDB + datos de demostración + la aplicación.

.DESCRIPTION
  1. Verifica los requisitos (.NET 8 SDK, Python 3, Podman o Docker).
  2. Levanta MongoDB (scripts\mongo-podman.ps1).
  3. Si la base está vacía (o con -Reiniciar), carga los datos de demostración.
  4. Crea appsettings.json (si no existe) apuntando al MongoDB detectado.
  5. Compila y abre la aplicación.

.EXAMPLE
  .\scripts\iniciar.ps1              # primera vez y siguientes
  .\scripts\iniciar.ps1 -Reiniciar   # borra los datos y vuelve a cargar la demo
  .\scripts\iniciar.ps1 -SinAbrir    # solo prepara MongoDB, datos y configuración
#>
param(
    [switch]$Reiniciar,
    [switch]$SinAbrir   # prepara todo pero no abre la app
)

$ErrorActionPreference = "Stop"
. "$PSScriptRoot\comun.ps1"
$raiz = Split-Path -Parent $PSScriptRoot

Write-Host "== Requisitos" -ForegroundColor Cyan
# Recién instalado con winget, dotnet puede no estar todavía en el PATH de esta terminal
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -and (Test-Path "$env:ProgramFiles\dotnet\dotnet.exe")) {
    $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not ((& dotnet --list-sdks) -match "^8\.")) {
    throw "Falta el .NET 8 SDK. Instálalo con:  winget install Microsoft.DotNet.SDK.8"
}
$motor = Get-MotorContenedores
$null = Get-Python
Write-Host "   .NET 8 SDK, Python 3 y ${motor}: OK"

Write-Host "`n== MongoDB" -ForegroundColor Cyan
& "$PSScriptRoot\mongo-podman.ps1"

$productos = [int](& $motor exec tienda-mongo mongosh licoreria_db --quiet --eval "db.producto.countDocuments()")
if ($Reiniciar -or $productos -eq 0) {
    Write-Host "`n== Datos de demostración" -ForegroundColor Cyan
    & "$PSScriptRoot\migrar-datos.ps1" -Demo
} else {
    Write-Host "`n== La base ya tiene datos ($productos productos). Usa -Reiniciar para recargar la demo."
}

$config = Join-Path $raiz "appsettings.json"
if (-not (Test-Path $config)) {
    $hostMongo = Get-HostMongo $motor
    (Get-Content (Join-Path $raiz "appsettings.example.json") -Raw) -replace "localhost", $hostMongo |
        Set-Content $config -Encoding UTF8
    Write-Host "`nSe creó appsettings.json apuntando a ${hostMongo}:27017"
}

if ($SinAbrir) { Write-Host "`nListo. Abre la app con:  dotnet run"; exit 0 }

Write-Host "`n== Compilando y abriendo la aplicación" -ForegroundColor Cyan
Write-Host "   Usuarios: admin / Admin123!   encargado / Encargado123!   cajero / Cajero123!   almacen / Almacen123!"
dotnet run --project (Join-Path $raiz "tiendaabarrotes.csproj")

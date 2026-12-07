<#
.SYNOPSIS
  Genera el paquete "listo para usar" (.zip) para un Release de GitHub.

.DESCRIPTION
  1. Publica la app como un solo .exe autocontenido para Windows x64 (no requiere instalar .NET).
  2. Escribe appsettings.json con la cadena de conexión indicada (p. ej. el MongoDB del servidor).
  3. Agrega LEEME.txt con los usuarios de demostración.
  4. Comprime todo en dist\TiendaAbarrotes-<version>-win-x64.zip

  La cadena de conexión NO se guarda en el repositorio; solo dentro del .zip.

.EXAMPLE
  .\scripts\publicar.ps1 -Version 1.0.0 -ConnectionString "mongodb://usuario:clave@servidor:27017/licoreria_db?authSource=licoreria_db&directConnection=true&tls=true&tlsInsecure=true"
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$ConnectionString,
    [int]$TimeoutSeconds = 15
)

$ErrorActionPreference = "Stop"
$raiz    = Split-Path -Parent $PSScriptRoot
$nombre  = "TiendaAbarrotes-$Version-win-x64"
$trabajo = Join-Path ([IO.Path]::GetTempPath()) "tienda-publicar"
$carpeta = Join-Path $trabajo "TiendaAbarrotes"
$dist    = Join-Path $raiz "dist"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -and (Test-Path "$env:ProgramFiles\dotnet\dotnet.exe")) {
    $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
}
if (Test-Path $trabajo) { Remove-Item -Recurse -Force $trabajo }
New-Item -ItemType Directory -Force $carpeta, $dist | Out-Null

Write-Host "1) Publicando .exe autocontenido..."
dotnet publish (Join-Path $raiz "tiendaabarrotes.csproj") -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $carpeta -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Falló dotnet publish" }
Rename-Item (Join-Path $carpeta "tiendaabarrotes.exe") "TiendaAbarrotes.exe"

Write-Host "2) Configuración..."
$config = [ordered]@{ Database = [ordered]@{ ConnectionString = $ConnectionString; Name = "licoreria_db"; TimeoutSeconds = $TimeoutSeconds } }
$config | ConvertTo-Json -Depth 3 | Set-Content (Join-Path $carpeta "appsettings.json") -Encoding UTF8

@"
TIENDA DE ABARROTES $Version
==========================

1. Descomprime esta carpeta en cualquier lugar (por ejemplo, el Escritorio).
2. Abre TiendaAbarrotes.exe
   - Si Windows muestra "Windows protegió su PC": clic en "Más información" > "Ejecutar de todas formas".
3. La primera ventana muestra el estado de la conexión con la base de datos; acepta.
4. Inicia sesión con alguno de estos usuarios de demostración:

   Usuario      Contraseña       Rol
   admin        Admin123!        Administrador (todo el sistema)
   encargado    Encargado123!    Encargado
   cajero       Cajero123!       Cajero
   almacen      Almacen123!      Almacenista

Requisitos: Windows 10/11 de 64 bits y conexión a internet.
La base de datos está en un servidor; solo acepta conexiones desde las redes autorizadas.
Si aparece "No se pudo conectar a MongoDB", tu red no está autorizada: pide que agreguen tu IP.

Código fuente y guía completa: https://github.com/JoseNahumPrietoV/Tienda-Abarrotes
"@ | Set-Content (Join-Path $carpeta "LEEME.txt") -Encoding UTF8

Write-Host "3) Comprimiendo..."
$zip = Join-Path $dist "$nombre.zip"
if (Test-Path $zip) { Remove-Item $zip }
# Entradas con "/" explícito: Compress-Archive y ZipFile de PowerShell 5.1 escriben "\",
# que algunos descompresores no entienden.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archivo = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($f in Get-ChildItem $carpeta -File -Recurse) {
        $rel = "TiendaAbarrotes/" + $f.FullName.Substring($carpeta.Length + 1).Replace("\", "/")
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archivo, $f.FullName, $rel, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archivo.Dispose() }
Remove-Item -Recurse -Force $trabajo
Write-Host "`nPaquete listo: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"

# Funciones compartidas por los scripts. Se carga con:  . "$PSScriptRoot\comun.ps1"

# Devuelve "podman" o "docker", el que esté instalado (prefiere Podman).
function Get-MotorContenedores {
    if (Get-Command podman -ErrorAction SilentlyContinue) { return "podman" }
    if (Get-Command docker -ErrorAction SilentlyContinue) { return "docker" }
    throw "No se encontró Podman ni Docker. Instala Podman Desktop (https://podman-desktop.io) o Docker Desktop."
}

# Host donde queda publicado el puerto de MongoDB.
# - Docker / Podman machine local -> localhost
# - Podman conectado por SSH a otro equipo (p. ej. la VM con Linux) -> la IP de ese equipo
function Get-HostMongo([string]$Motor) {
    if ($Motor -eq "podman") {
        $uri = (& podman system connection list --format "{{.Default}} {{.URI}}" 2>$null |
                Where-Object { $_ -like "true *" } | Select-Object -First 1)
        if ($uri -match "ssh://[^@]+@([^:/]+)") {
            $h = $Matches[1]
            if ($h -ne "127.0.0.1" -and $h -ne "localhost") { return $h }
        }
    }
    return "localhost"
}

# Devuelve el comando para ejecutar Python 3 ("python" o "py").
function Get-Python {
    foreach ($c in @("python", "py")) {
        if (Get-Command $c -ErrorAction SilentlyContinue) {
            $v = & $c --version 2>&1
            if ("$v" -match "Python 3") { return $c }
        }
    }
    throw "No se encontró Python 3. Instálalo desde https://www.python.org/downloads/ (marca 'Add python.exe to PATH')."
}

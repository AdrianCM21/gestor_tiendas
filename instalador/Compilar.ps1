param(
    [Parameter(Mandatory)][string] $Version,
    [string] $ArchivoPostgres,
    [string] $CompiladorInno,
    [string] $RedistribuibleVc,
    [switch] $SoloPreparar,
    [switch] $SinRestaurar
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^[0-9]+(\.[0-9]+){2}$') {
    throw 'Indica una version con el formato mayor.menor.parche.'
}

$Raiz = Split-Path -Parent $PSScriptRoot
$Insumos = Join-Path $Raiz 'artifacts/insumos'
$PrefijoInno = Join-Path $Insumos 'prefijo-inno'
if (-not $ArchivoPostgres) { $ArchivoPostgres = Join-Path $Insumos 'p16-win.zip' }
if (-not $CompiladorInno) { $CompiladorInno = Join-Path $PrefijoInno 'drive_c/InnoSetup/ISCC.exe' }
if (-not $RedistribuibleVc) { $RedistribuibleVc = Join-Path $Insumos 'vc_redist.x64.exe' }

if (-not (Test-Path -LiteralPath $ArchivoPostgres -PathType Leaf)) {
    throw "No se encontro el archivo de PostgreSQL en: $ArchivoPostgres"
}
$hashPostgres = '0e826c1a89861d42ebd2cbbb39a98a6ee500e5a4777851b28649351813a9dd96'
if ((Get-FileHash -LiteralPath $ArchivoPostgres -Algorithm SHA256).Hash -ne $hashPostgres) {
    throw 'El archivo debe ser el ZIP oficial de PostgreSQL 16.16-4 para Windows x64.'
}
if (-not $SoloPreparar) {
    if (-not (Test-Path -LiteralPath $CompiladorInno -PathType Leaf)) {
        throw "No se encontro ISCC.exe en: $CompiladorInno. Indica otra ruta con -CompiladorInno."
    }
    $CompiladorInno = (Resolve-Path -LiteralPath $CompiladorInno).Path
    if (-not (Test-Path -LiteralPath $RedistribuibleVc -PathType Leaf)) {
        throw "No se encontro vc_redist.x64.exe en: $RedistribuibleVc. Indica otra ruta con -RedistribuibleVc."
    }
}

$Salida = Join-Path $Raiz "artifacts/windows/$Version"
foreach ($componente in 'Desktop', 'Servicio') {
    $proyecto = Join-Path $Raiz "src/GestionTiendas.$componente/GestionTiendas.$componente.csproj"
    $publicacion = Join-Path $Salida $componente
    $opciones = @('--configuration', 'Release', '--runtime', 'win-x64', '--self-contained', 'true',
        "-p:Version=$Version", '--output', $publicacion)
    if ($SinRestaurar) { $opciones += '--no-restore' }
    dotnet publish $proyecto @opciones
    if ($LASTEXITCODE -ne 0) { throw "Fallo al publicar $componente." }

    $activos = Get-Content (Join-Path (Split-Path $proyecto) 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    $dependencias = Get-Content (Join-Path $publicacion "GestionTiendas.$componente.deps.json") -Raw | ConvertFrom-Json -AsHashtable
    foreach ($runtime in $dependencias.libraries.Keys -like 'runtimepack.*') {
        $nombre, $versionRuntime = $runtime.Substring('runtimepack.'.Length).Split('/')
        $paqueteRuntime = $activos.packageFolders.Keys |
            ForEach-Object { Join-Path $_ "$($nombre.ToLowerInvariant())/$versionRuntime" } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } |
            Select-Object -First 1
        if (-not $paqueteRuntime) { throw "No se encuentran los avisos de $nombre." }
        $avisos = Join-Path $publicacion "Licencias/$nombre"
        New-Item -ItemType Directory -Path $avisos -Force | Out-Null
        Get-ChildItem -LiteralPath $paqueteRuntime -File |
            Where-Object { $_.Name -match '^(LICENSE|THIRD.PARTY.NOTICES)(\.|$)' } |
            Copy-Item -Destination $avisos
    }
}

$postgres = Join-Path $Salida 'PostgreSQL'
$temporal = Join-Path $Salida ("postgres-" + [Guid]::NewGuid().ToString('N'))
try {
    Expand-Archive -LiteralPath $ArchivoPostgres -DestinationPath $temporal
    $origen = Join-Path $temporal 'pgsql'
    foreach ($archivo in 'bin/initdb.exe', 'bin/pg_ctl.exe', 'bin/postgres.exe', 'share/postgresql.conf.sample') {
        if (-not (Test-Path (Join-Path $origen $archivo) -PathType Leaf)) { throw "Falta PostgreSQL: $archivo" }
    }
    foreach ($opcional in 'pgAdmin 4', 'StackBuilder', 'pgAdmin_3rd_party_licenses.txt', 'pgAdmin_license.txt', 'StackBuilder_3rd_party_licenses.txt') {
        Remove-Item -LiteralPath (Join-Path $origen $opcional) -Recurse -Force
    }
    if (Test-Path -LiteralPath $postgres) { Remove-Item -LiteralPath $postgres -Recurse -Force }
    Move-Item -LiteralPath $origen -Destination $postgres
} finally {
    if (Test-Path -LiteralPath $temporal) { Remove-Item -LiteralPath $temporal -Recurse -Force }
}

if ($SoloPreparar) { return }
$prerequisitos = Join-Path $Salida 'Prerequisitos'
New-Item -ItemType Directory -Path $prerequisitos -Force | Out-Null
Copy-Item -LiteralPath $RedistribuibleVc -Destination (Join-Path $prerequisitos 'vc_redist.x64.exe') -Force
$guion = Join-Path $PSScriptRoot 'GestionTiendas.iss'
if ($IsLinux) {
    if (-not $env:WINEPREFIX -and (Test-Path -LiteralPath $PrefijoInno -PathType Container)) {
        $env:WINEPREFIX = $PrefijoInno
    }
    $comandoWine = if (Get-Command wine64 -ErrorAction SilentlyContinue) { 'wine64' } else { 'wine' }
    $salidaWine = (& winepath -w $Salida).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo convertir la ruta del paquete para Wine.' }
    $guionWine = (& winepath -w $guion).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo convertir la ruta del instalador para Wine.' }
    & $comandoWine $CompiladorInno "/DVersion=$Version" "/DPaquete=$salidaWine" $guionWine
} else {
    & $CompiladorInno "/DVersion=$Version" "/DPaquete=$Salida" $guion
}
if ($LASTEXITCODE -ne 0) { throw 'Fallo al generar el instalador.' }

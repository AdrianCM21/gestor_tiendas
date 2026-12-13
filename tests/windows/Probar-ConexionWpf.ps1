#Requires -Version 5.1
#Requires -PSEdition Desktop

param(
    [Parameter(Mandatory)][string] $Aplicacion,
    [string] $VersionContrato = '1.0'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

function Esperar-Resultado {
    param([scriptblock] $Consultar, [string] $Descripcion)

    $reloj = [System.Diagnostics.Stopwatch]::StartNew()
    do {
        $resultado = & $Consultar
        if ($resultado) { return $resultado }
        Start-Sleep -Milliseconds 100
    } while ($reloj.Elapsed.TotalSeconds -lt 15)

    throw "Tiempo agotado: $Descripcion."
}

function Buscar-Control {
    param([string] $Id)

    $condicion = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    $ventana.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condicion)
}

function Probar-Escenario {
    param([string] $Nombre, [string] $Url, [string] $Mensaje)

    $entrada = Buscar-Control 'DireccionServicio'
    $boton = Buscar-Control 'ProbarConexion'
    $entrada.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Url)
    $boton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

    $texto = Esperar-Resultado {
        $estado = Buscar-Control 'EstadoConexion'
        if ($estado -and $estado.Current.Name -match $Mensaje) { $estado.Current.Name }
    } "$Nombre, mensaje esperado: $Mensaje"
    Write-Output "OK - $($Nombre): $texto"
}

$ejecutable = (Resolve-Path -LiteralPath $Aplicacion).Path
$versionAplicacion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($ejecutable).ProductVersion
Write-Output "F00-02 - $([Environment]::OSVersion.VersionString) - GestionTiendas $versionAplicacion"
$preferencias = Join-Path ([System.IO.Path]::GetTempPath()) "GestionTiendas-F00-$([guid]::NewGuid())"
$variable = 'GESTION_TIENDAS_PREFERENCIAS_DIR'
$valorAnterior = [Environment]::GetEnvironmentVariable($variable)
$servidor = $null
$proceso = $null

try {
    New-Item -ItemType Directory -Path $preferencias | Out-Null
    [Environment]::SetEnvironmentVariable($variable, $preferencias)
    $servidor = Start-Job -FilePath (Join-Path $PSScriptRoot 'ServidorEstado.Prueba.ps1') -ArgumentList $VersionContrato
    $puerto = Esperar-Resultado {
        Receive-Job $servidor -Keep | Select-Object -First 1
    } 'arranque del servidor de prueba'
    $direccion = "http://127.0.0.1:$puerto"

    $proceso = Start-Process -FilePath $ejecutable -PassThru
    $ventana = Esperar-Resultado {
        $proceso.Refresh()
        if ($proceso.HasExited) { throw "La aplicacion se cerro con codigo $($proceso.ExitCode)." }
        if ($proceso.MainWindowHandle -ne [IntPtr]::Zero) {
            [System.Windows.Automation.AutomationElement]::FromHandle($proceso.MainWindowHandle)
        }
    } 'apertura de la pantalla WPF'

    Probar-Escenario 'Servicio disponible' $direccion '^Conectado\.'
    Probar-Escenario 'Base no disponible' $direccion 'base del negocio.*no est.*disponible'
    Probar-Escenario 'Contrato incompatible' $direccion 'versiones compatibles'
    Probar-Escenario 'Direccion invalida' 'no-es-una-url' 'una direcci.*como http'
    Write-Output 'F00-02: 4 de 4 escenarios aprobados.'
}
finally {
    if ($proceso -and -not $proceso.HasExited) {
        $proceso.CloseMainWindow() | Out-Null
        if (-not $proceso.WaitForExit(3000)) {
            Stop-Process -Id $proceso.Id
            $proceso.WaitForExit()
        }
    }
    if ($servidor) { Remove-Job $servidor -Force }
    [Environment]::SetEnvironmentVariable($variable, $valorAnterior)
    if (Test-Path -LiteralPath $preferencias) { Remove-Item -LiteralPath $preferencias -Recurse -Force }
}

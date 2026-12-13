param([Parameter(Mandatory)][string] $VersionContrato)

$ErrorActionPreference = 'Stop'
$respuestas = @(
    @{ Estado = '200 OK'; Version = $VersionContrato; BaseDisponible = $true },
    @{ Estado = '503 Service Unavailable'; Version = $VersionContrato; BaseDisponible = $false },
    @{ Estado = '200 OK'; Version = "$VersionContrato-incompatible"; BaseDisponible = $true }
)
$servidor = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
$servidor.Start()
try {
    $servidor.LocalEndpoint.Port
    foreach ($respuesta in $respuestas) {
        $conexion = $servidor.AcceptTcpClient()
        try {
            $conexion.ReceiveTimeout = 5000
            $canal = $conexion.GetStream()
            $lector = [System.IO.StreamReader]::new($canal, [System.Text.Encoding]::ASCII, $false, 1024, $true)
            try {
                if ($lector.ReadLine() -notmatch '^GET /api/v1/estado HTTP/1\.[01]$') {
                    throw 'El cliente no consulto GET /api/v1/estado.'
                }
                do { $linea = $lector.ReadLine() } while ($linea)
            }
            finally { $lector.Dispose() }

            $json = @{ version = $respuesta.Version; baseDisponible = $respuesta.BaseDisponible } | ConvertTo-Json -Compress
            $cuerpo = [System.Text.Encoding]::UTF8.GetBytes($json)
            $encabezado = "HTTP/1.1 $($respuesta.Estado)`r`nContent-Type: application/json`r`nContent-Length: $($cuerpo.Length)`r`nConnection: close`r`n`r`n"
            $bytes = [System.Text.Encoding]::ASCII.GetBytes($encabezado)
            $canal.Write($bytes, 0, $bytes.Length)
            $canal.Write($cuerpo, 0, $cuerpo.Length)
        }
        finally { $conexion.Dispose() }
    }
}
finally { $servidor.Stop() }

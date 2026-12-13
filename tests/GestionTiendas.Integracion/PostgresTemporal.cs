using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Npgsql;
using Xunit;

namespace GestionTiendas.Integracion;

internal sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(PostgresTemporal.VariableBinarios)))
        {
            Skip = $"Definí {PostgresTemporal.VariableBinarios} para ejecutar con PostgreSQL real.";
        }
    }
}

internal sealed class PostgresTemporal : IAsyncDisposable
{
    internal const string VariableBinarios = "GESTION_TIENDAS_POSTGRES_BIN";
    private const string Usuario = "gestion_tiendas_pruebas";
    private readonly string binarios = Environment.GetEnvironmentVariable(VariableBinarios)!;
    private readonly int puerto = SeleccionarPuerto();
    private readonly string carpeta = Directory.CreateTempSubdirectory("gestiontiendas-postgres-").FullName;
    private readonly string clave = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private string Datos => Path.Combine(carpeta, "datos");
    private string Registro => Path.Combine(carpeta, "postgres.log");

    public string Conexion => new NpgsqlConnectionStringBuilder
    {
        Host = IPAddress.Loopback.ToString(),
        Port = puerto,
        Database = "postgres",
        Username = Usuario,
        Password = clave,
        Timeout = 2,
        CommandTimeout = 2
    }.ConnectionString;

    public async Task PrepararAsync()
    {
        var archivoClave = Path.Combine(carpeta, "clave");
        await File.WriteAllTextAsync(archivoClave, clave + Environment.NewLine);
        try
        {
            await EjecutarAsync("initdb", "-D", Datos, "-U", Usuario,
                "--auth=scram-sha-256", "--no-locale", "--encoding=UTF8", $"--pwfile={archivoClave}");
        }
        finally
        {
            File.Delete(archivoClave);
        }

        await File.AppendAllTextAsync(Path.Combine(Datos, "postgresql.auto.conf"),
            $"\nlisten_addresses = '127.0.0.1'\nport = {puerto}\nunix_socket_directories = ''\n");
    }

    public async Task IniciarAsync()
    {
        await EjecutarAsync("pg_ctl", "-D", Datos, "-l", Registro, "-w", "-t", "20", "start");
    }

    public async Task DetenerAsync()
    {
        await EjecutarAsync("pg_ctl", "-D", Datos, "-w", "-t", "20", "-m", "fast", "stop");
    }

    public async ValueTask DisposeAsync()
    {
        if (File.Exists(Path.Combine(Datos, "postmaster.pid")))
        {
            await DetenerAsync();
        }

        Directory.Delete(carpeta, recursive: true);
    }

    private async Task EjecutarAsync(string comando, params string[] argumentos)
    {
        var nombre = OperatingSystem.IsWindows() ? comando + ".exe" : comando;
        var inicio = new ProcessStartInfo(Path.Combine(binarios, nombre))
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var proceso = Process.Start(inicio) ?? throw new InvalidOperationException($"No se inició {comando}.");
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        try
        {
            await proceso.WaitForExitAsync(limite.Token);
        }
        catch (OperationCanceledException)
        {
            if (!proceso.HasExited)
            {
                proceso.Kill(entireProcessTree: true);
            }

            await proceso.WaitForExitAsync();
            throw new TimeoutException($"{comando} no terminó a tiempo en la instancia temporal.");
        }

        var textoSalida = await salida;
        var textoErrores = await errores;
        if (proceso.ExitCode != 0)
        {
            var registro = File.Exists(Registro) ? await File.ReadAllTextAsync(Registro) : string.Empty;
            throw new InvalidOperationException($"{comando} falló ({proceso.ExitCode}).\n{textoSalida}\n{textoErrores}\n{registro}");
        }
    }

    private static int SeleccionarPuerto()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

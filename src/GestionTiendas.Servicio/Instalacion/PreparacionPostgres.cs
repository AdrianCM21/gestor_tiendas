using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using GestionTiendas.Contratos;
using Npgsql;

namespace GestionTiendas.Servicio.Instalacion;

[SupportedOSPlatform("windows")]
internal static class PreparacionPostgres
{
    private const int Puerto = 55432;
    private const string Nombre = "gestion_tiendas";

    public static async Task Ejecutar(string binarios, string carpeta)
    {
        var datos = Path.Combine(carpeta, "pgdata");
        var configuracion = Path.Combine(carpeta, "servicio.json");
        var pendiente = Path.Combine(carpeta, "servicio.pendiente.json");
        if (File.Exists(Path.Combine(datos, "PG_VERSION")))
        {
            if (!File.Exists(configuracion))
                File.Move(pendiente, configuracion);
            return;
        }
        if (Directory.Exists(datos) || File.Exists(configuracion))
            throw new InvalidOperationException("Ya existen datos o una configuración. Revisá la instalación anterior.");

        var raiz = new DirectoryInfo(carpeta);
        if (raiz.Exists && raiz.EnumerateFileSystemInfos().Any(item => item.FullName != pendiente))
            throw new InvalidOperationException("La carpeta de datos ya contiene archivos de otra instalación.");

        var seguridadRaiz = Permisos(WellKnownSidType.LocalServiceSid, FileSystemRights.ReadAndExecute);
        if (raiz.Exists)
            raiz.SetAccessControl(seguridadRaiz);
        else
            raiz.Create(seguridadRaiz);
        File.Delete(pendiente);

        var trabajo = Path.Combine(carpeta, "preparacion-" + Guid.NewGuid().ToString("N"));
        var cluster = Path.Combine(trabajo, "pgdata");
        Directory.CreateDirectory(trabajo);
        var sePuedeLimpiar = true;
        try
        {
            var claveInicial = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var archivoClave = Path.Combine(trabajo, "clave-inicial");
            await File.WriteAllTextAsync(archivoClave, claveInicial + "\n");
            await EjecutarPrograma(binarios, "initdb", "-D", cluster, "-U", "postgres",
                "--auth=scram-sha-256", "--encoding=UTF8", "--locale=C", "--pwfile=" + archivoClave);
            File.Delete(archivoClave);

            await File.AppendAllTextAsync(Path.Combine(cluster, "postgresql.conf"),
                $"\nlisten_addresses = '127.0.0.1'\nport = {Puerto}\n");
            var claveServicio = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            sePuedeLimpiar = false;
            await EjecutarPrograma(binarios, "pg_ctl", "start", "-D", cluster, "-w", "-t", "25",
                "-l", Path.Combine(trabajo, "postgres.log"));
            try
            {
                await using var administrador = await Conectar("postgres", "postgres", claveInicial);
                await using (var rol = new NpgsqlCommand($"CREATE ROLE {Nombre} LOGIN PASSWORD '{claveServicio}'", administrador))
                    await rol.ExecuteNonQueryAsync();
                await using (var crear = new NpgsqlCommand($"CREATE DATABASE {Nombre} OWNER {Nombre}", administrador))
                    await crear.ExecuteNonQueryAsync();
                await using (var desactivar = new NpgsqlCommand("ALTER ROLE postgres PASSWORD NULL", administrador))
                    await desactivar.ExecuteNonQueryAsync();
                await using var comprobacion = await Conectar(Nombre, Nombre, claveServicio);
            }
            finally
            {
                await EjecutarPrograma(binarios, "pg_ctl", "stop", "-D", cluster, "-w", "-t", "25", "-m", "fast");
                sePuedeLimpiar = true;
            }

            // Los archivos creados por initdb conservan sus ACL al mover el clúster.
            AplicarPermisosCluster(cluster);
            var json = JsonSerializer.Serialize(new
            {
                Urls = EstadoServicio.DireccionLocal,
                ConnectionStrings = new { GestionTiendas = Cadena(Nombre, Nombre, claveServicio).ConnectionString }
            });
            await File.WriteAllTextAsync(pendiente, json);
            Directory.Move(cluster, datos);
            File.Move(pendiente, configuracion);
        }
        finally
        {
            if (sePuedeLimpiar)
                Directory.Delete(trabajo, recursive: true);
        }
    }

    private static DirectorySecurity Permisos(WellKnownSidType identidad, FileSystemRights derechos)
    {
        var seguridad = new DirectorySecurity();
        seguridad.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        Conceder(seguridad, WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl);
        Conceder(seguridad, WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl);
        Conceder(seguridad, identidad, derechos);
        return seguridad;
    }

    private static void Conceder(DirectorySecurity seguridad, WellKnownSidType identidad, FileSystemRights derechos)
    {
        var sid = new SecurityIdentifier(identidad, null);
        seguridad.AddAccessRule(new FileSystemAccessRule(sid, derechos,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
    }

    private static void AplicarPermisosCluster(string cluster)
    {
        var seguridad = Permisos(WellKnownSidType.NetworkServiceSid, FileSystemRights.Modify);
        new DirectoryInfo(cluster).SetAccessControl(seguridad);
    }

    private static NpgsqlConnectionStringBuilder Cadena(string baseDatos, string usuario, string clave) =>
        new()
        {
            Host = "127.0.0.1", Port = Puerto, Database = baseDatos, Username = usuario,
            Password = clave, Timeout = 3, Pooling = false
        };

    private static async ValueTask<NpgsqlConnection> Conectar(string baseDatos, string usuario, string clave)
    {
        var conexion = new NpgsqlConnection(Cadena(baseDatos, usuario, clave).ConnectionString);
        try
        {
            await conexion.OpenAsync();
            return conexion;
        }
        catch
        {
            await conexion.DisposeAsync();
            throw;
        }
    }

    private static async Task EjecutarPrograma(string carpeta, string programa, params string[] argumentos)
    {
        var opciones = new ProcessStartInfo(Path.Combine(carpeta, programa + ".exe"))
        {
            UseShellExecute = false, CreateNoWindow = true
        };
        foreach (var argumento in argumentos)
            opciones.ArgumentList.Add(argumento);
        using var proceso = Process.Start(opciones) ?? throw new InvalidOperationException($"No inició {programa}.");
        await proceso.WaitForExitAsync();
        if (proceso.ExitCode != 0)
            throw new InvalidOperationException($"{programa} devolvió {proceso.ExitCode}.");
    }
}

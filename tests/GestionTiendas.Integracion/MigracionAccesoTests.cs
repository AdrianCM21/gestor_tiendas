using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace GestionTiendas.Integracion;

public sealed class MigracionAccesoTests
{
    private const string MigracionAcceso = "20261212000000_InicialAcceso";

    [PostgresFact]
    public async Task F02_03_PrimeraMigracion_CreaTablasYAlRepetirConservaUnaSolaEntrada()
    {
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();

        var opciones = new DbContextOptionsBuilder<NegocioDbContext>()
            .UseNpgsql(postgres.Conexion)
            .Options;

        await using (var db = new NegocioDbContext(opciones))
        {
            Assert.False(db.Database.HasPendingModelChanges());
            await db.GetService<IMigrator>().MigrateAsync(MigracionAcceso);

            var tablas = await ObtenerTablasPublicasAsync(postgres.Conexion);
            Assert.Contains("rol", tablas);
            Assert.Contains("empleado", tablas);
            Assert.Contains("usuario", tablas);
            Assert.Contains("sesion", tablas);

            var roles = await db.Roles.OrderBy(r => r.Id).ToListAsync();
            Assert.Collection(roles,
                r => Assert.Equal(RolesAcceso.Gerente, r.Codigo),
                r => Assert.Equal(RolesAcceso.Vendedor, r.Codigo));
        }

        // Volver a aplicar la migración debe ser idempotente y conservar una sola entrada.
        await using (var db = new NegocioDbContext(opciones))
        {
            await db.GetService<IMigrator>().MigrateAsync(MigracionAcceso);

            var aplicadas = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            Assert.Single(aplicadas);
            Assert.Equal(MigracionAcceso, aplicadas[0]);

            var pendientes = (await db.Database.GetPendingMigrationsAsync()).ToList();
            Assert.Equal(db.Database.GetMigrations().Skip(1), pendientes);
        }
    }

    private static async Task<List<string>> ObtenerTablasPublicasAsync(string conexion)
    {
        await using var conn = new NpgsqlConnection(conexion);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT tablename FROM pg_catalog.pg_tables WHERE schemaname = 'public' ORDER BY tablename;",
            conn);
        var tablas = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tablas.Add(reader.GetString(0));
        }

        return tablas;
    }
}


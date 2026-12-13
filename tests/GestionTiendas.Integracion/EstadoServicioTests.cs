using System.Net;
using System.Net.Http.Json;
using GestionTiendas.Contratos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace GestionTiendas.Integracion;

public sealed class EstadoServicioTests
{
    [Fact]
    public async Task SinConexionConfigurada_Responde503ConUnaVersion()
    {
        using var app = CrearServicio(string.Empty);
        using var cliente = app.CreateClient();

        await ComprobarEstado(cliente, HttpStatusCode.ServiceUnavailable, disponible: false);
    }

    [PostgresFact]
    public async Task ConPostgresReal_PasaDeDisponibleANoDisponibleYSeRecupera()
    {
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion);
        using var cliente = app.CreateClient();

        await ComprobarEstado(cliente, HttpStatusCode.OK, disponible: true);

        await postgres.DetenerAsync();
        await ComprobarEstado(cliente, HttpStatusCode.ServiceUnavailable, disponible: false);

        await postgres.IniciarAsync();
        await ComprobarEstado(cliente, HttpStatusCode.OK, disponible: true);
    }

    private static WebApplicationFactory<Program> CrearServicio(string conexion)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("ConnectionStrings:GestionTiendas", conexion));
    }

    private static async Task ComprobarEstado(HttpClient cliente, HttpStatusCode codigo, bool disponible)
    {
        using var respuesta = await cliente.GetAsync(EstadoServicio.Ruta);
        Assert.Equal(codigo, respuesta.StatusCode);

        var estado = await respuesta.Content.ReadFromJsonAsync<EstadoServicio>();
        Assert.Equal(new EstadoServicio(EstadoServicio.VersionActual, disponible), estado);
    }
}

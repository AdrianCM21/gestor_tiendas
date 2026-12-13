using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static GestionTiendas.Integracion.AccesoYPermisosTests;

namespace GestionTiendas.Integracion;

public sealed class StockTests
{
    [PostgresFact]
    public async Task F03_02_RecepcionAtomica_ConReintentosConcurrentes()
    {
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion, TimeProvider.System);
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<NegocioDbContext>().GetService<IMigrator>()
                .MigrateAsync("20261213130624_InicialCatalogo");
        using var http = app.CreateClient();
        const string clave = "clave-integracion-stock";
        using var inicial = await http.PostAsJsonAsync(RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Gerente stock", null, "gerente", clave));
        Assert.Equal(HttpStatusCode.Created, inicial.StatusCode);
        var token = (await IniciarSesionAsync(http, "gerente", clave)).Token;
        async Task<JsonElement> Pedir(HttpMethod metodo, string ruta, HttpStatusCode esperado, object? datos = null, string? sesion = null)
        {
            using var req = CrearRequest(metodo, "/api/v1/" + ruta, sesion ?? token, datos);
            using var res = await http.SendAsync(req);
            Assert.Equal(esperado, res.StatusCode);
            return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<JsonElement>() : default;
        }

        var prod = new { nombre = "Arroz", codigos = new[] { "001" }, unidad = "un", precioLista = 9000, tasaIva = 10, activo = true };
        var productoId = (await Pedir(HttpMethod.Post, "catalogo/productos", HttpStatusCode.Created, prod)).GetProperty("id").GetInt64();
        var proveedorId = (await Pedir(HttpMethod.Post, "catalogo/proveedores", HttpStatusCode.Created,
            new { nombre = "Proveedor", activo = true })).GetProperty("id").GetInt64();
        var ubicacionId = (await Pedir(HttpMethod.Post, "catalogo/ubicaciones", HttpStatusCode.Created,
            new { nombre = "Depósito", codigo = "01", activo = true })).GetProperty("id").GetInt64();

        await MigrarAsync(app);
        await MigrarAsync(app);
        using (var scope = app.Services.CreateScope())
            Assert.False(scope.ServiceProvider.GetRequiredService<NegocioDbContext>().Database.HasPendingModelChanges());
        const string recepciones = "stock/recepciones";
        const string ajustes = "stock/ajustes";
        var ajuste = new { operacionId = Guid.NewGuid(), ubicacionId, motivo = "Inventario inicial",
            lineas = new[] { new { productoId, cantidadDelta = 10m } } };
        await Pedir(HttpMethod.Post, ajustes, HttpStatusCode.Created, ajuste);
        var recepcion = new { operacionId = Guid.NewGuid(), ubicacionId, proveedorId,
            lineas = new[] { new { productoId, cantidad = 5m, costoUnitario = 4200m } } };

        using var primera = CrearRequest(HttpMethod.Post, "/api/v1/" + recepciones, token, recepcion);
        using var segunda = CrearRequest(HttpMethod.Post, "/api/v1/" + recepciones, token, recepcion);
        var respuestas = await Task.WhenAll(http.SendAsync(primera), http.SendAsync(segunda));
        using var r1 = respuestas[0];
        using var r2 = respuestas[1];
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Created }, respuestas.Select(r => r.StatusCode).Order());
        var primeraFicha = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var segundaFicha = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(primeraFicha.GetProperty("id").GetInt64(), segundaFicha.GetProperty("id").GetInt64());

        await Pedir(HttpMethod.Post, recepciones, HttpStatusCode.Conflict,
            recepcion with { lineas = [new { productoId, cantidad = 8m, costoUnitario = 4200m }] });
        await Pedir(HttpMethod.Post, recepciones, HttpStatusCode.BadRequest,
            recepcion with { operacionId = Guid.NewGuid(), lineas = [.. recepcion.lineas,
                new { productoId = long.MaxValue, cantidad = 3m, costoUnitario = 10m }] });
        await Pedir(HttpMethod.Post, ajustes, HttpStatusCode.Conflict,
            ajuste with { operacionId = Guid.NewGuid(), lineas = [new { productoId, cantidadDelta = -16m }] });

        await Pedir(HttpMethod.Put, $"catalogo/productos/{productoId}", HttpStatusCode.Conflict, prod with { unidad = "kg" });
        var empleado = await CrearEmpleadoAsync(http, token, "Vendedor", null);
        await CrearCuentaAsync(http, token, empleado.Id, "vendedor", clave, RolesAcceso.Vendedor);
        var vendedor = (await IniciarSesionAsync(http, "vendedor", clave)).Token;
        await Pedir(HttpMethod.Post, recepciones, HttpStatusCode.Forbidden, recepcion, vendedor);
        await Pedir(HttpMethod.Post, ajustes, HttpStatusCode.Forbidden, ajuste, vendedor);
        var saldos = await Pedir(HttpMethod.Get, "stock/existencias", HttpStatusCode.OK, sesion: vendedor);
        Assert.Equal(15m, Assert.Single(saldos.EnumerateArray()).GetProperty("cantidad").GetDecimal());
        var historial = await Pedir(HttpMethod.Get, "stock/movimientos", HttpStatusCode.OK);
        Assert.Equal(2, historial.GetArrayLength());
        Assert.Equal(0, (await Pedir(HttpMethod.Get, "stock/movimientos?pagina=2", HttpStatusCode.OK)).GetArrayLength());
        await Pedir(HttpMethod.Get, recepciones, HttpStatusCode.Forbidden, sesion: vendedor);
        var compras = await Pedir(HttpMethod.Get, recepciones, HttpStatusCode.OK);
        var compra = Assert.Single(compras.EnumerateArray());
        Assert.Equal(proveedorId, compra.GetProperty("proveedorId").GetInt64());
        Assert.Equal(4200m, compra.GetProperty("lineas")[0].GetProperty("costoUnitario").GetDecimal());

        using var retiro1 = CrearRequest(HttpMethod.Post, "/api/v1/" + ajustes, token,
            ajuste with { operacionId = Guid.NewGuid(), lineas = [new { productoId, cantidadDelta = -10m }] });
        using var retiro2 = CrearRequest(HttpMethod.Post, "/api/v1/" + ajustes, token,
            ajuste with { operacionId = Guid.NewGuid(), lineas = [new { productoId, cantidadDelta = -10m }] });
        var retiros = await Task.WhenAll(http.SendAsync(retiro1), http.SendAsync(retiro2));
        using var a1 = retiros[0];
        using var a2 = retiros[1];
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, retiros.Select(r => r.StatusCode).Order());
        var saldoFinal = await Pedir(HttpMethod.Get, $"stock/existencias?ubicacionId={ubicacionId}", HttpStatusCode.OK);
        Assert.Equal(5m, Assert.Single(saldoFinal.EnumerateArray()).GetProperty("cantidad").GetDecimal());

    }
}

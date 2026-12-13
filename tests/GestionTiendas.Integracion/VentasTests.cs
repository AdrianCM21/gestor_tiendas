using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GestionTiendas.Contratos.Acceso;
using Xunit;
using static GestionTiendas.Integracion.AccesoYPermisosTests;

namespace GestionTiendas.Integracion;

public sealed class VentasTests
{
    [PostgresFact]
    public async Task F04_Corte1_CalculaElCarritoYConservaElPrecioAlAgregar()
    {
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion, TimeProvider.System);
        await MigrarAsync(app);
        using var http = app.CreateClient();
        const string clave = "clave-pruebas-ventas";
        using var inicial = await http.PostAsJsonAsync(RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Gerente ventas", null, "gerente", clave));
        Assert.Equal(HttpStatusCode.Created, inicial.StatusCode);
        var gerente = (await IniciarSesionAsync(http, "gerente", clave)).Token;
        var empleado = await CrearEmpleadoAsync(http, gerente, "Vendedor", null);
        await CrearCuentaAsync(http, gerente, empleado.Id, "vendedor", clave, RolesAcceso.Vendedor);
        var vendedor = (await IniciarSesionAsync(http, "vendedor", clave)).Token;

        async Task<JsonElement> Enviar(string token, HttpMethod verbo, string ruta, object datos, HttpStatusCode esperado)
        {
            using var req = CrearRequest(verbo, "/api/v1/" + ruta, token, datos);
            using var res = await http.SendAsync(req);
            Assert.Equal(esperado, res.StatusCode);
            return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<JsonElement>() : default;
        }

        const string productos = "catalogo/productos";
        const string precios = "ventas/carritos/precios";
        const string calculo = "ventas/carritos/calculo";
        var arroz = new { nombre = "Arroz", codigos = new[] { "001234" }, unidad = "un", precioLista = 8000, tasaIva = 10, activo = true };
        var ficha = await Enviar(gerente, HttpMethod.Post, productos, arroz, HttpStatusCode.Created);
        var productoId = ficha.GetProperty("id").GetInt64();
        var carritoId = Guid.NewGuid();
        var precio = (await Enviar(vendedor, HttpMethod.Post, precios, new { carritoId, productoId }, HttpStatusCode.OK))
            .GetProperty("precioProtegido").GetString();
        var solicitud = new { carritoId, descuentoPorcentaje = 0m, lineas = new[]
            { new { precioProtegido = precio, cantidad = 2m, descuentoPorcentaje = 0m } } };

        await Enviar(gerente, HttpMethod.Put, $"{productos}/{productoId}", arroz with { precioLista = 9000 }, HttpStatusCode.OK);
        var previo = await Enviar(vendedor, HttpMethod.Post, calculo, solicitud, HttpStatusCode.OK);
        Assert.Equal(16_000m, previo.GetProperty("total").GetDecimal());
        Assert.Equal(1455m, previo.GetProperty("iva").GetDecimal());

        var otroCarrito = Guid.NewGuid();
        var otroPrecio = (await Enviar(vendedor, HttpMethod.Post, precios,
            new { carritoId = otroCarrito, productoId }, HttpStatusCode.OK)).GetProperty("precioProtegido").GetString();
        var nuevo = await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with
            { carritoId = otroCarrito, lineas = [solicitud.lineas[0] with { precioProtegido = otroPrecio }] }, HttpStatusCode.OK);
        Assert.Equal(18_000m, nuevo.GetProperty("total").GetDecimal());
        await Enviar(gerente, HttpMethod.Post, calculo, solicitud, HttpStatusCode.BadRequest);
        await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with { carritoId = otroCarrito }, HttpStatusCode.BadRequest);
        await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with
            { lineas = [solicitud.lineas[0] with { cantidad = 1.5m }] }, HttpStatusCode.BadRequest);

        var alTope = await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with { descuentoPorcentaje = 10m }, HttpStatusCode.OK);
        Assert.False(alTope.GetProperty("requiereAutorizacionDescuento").GetBoolean());
        Assert.Equal(14_400m, alTope.GetProperty("total").GetDecimal());
        var superior = await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with
            { lineas = [solicitud.lineas[0] with { descuentoPorcentaje = 11m }] }, HttpStatusCode.OK);
        Assert.True(superior.GetProperty("requiereAutorizacionDescuento").GetBoolean());
        Assert.Equal(14_240m, superior.GetProperty("total").GetDecimal());
        await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with
            { descuentoPorcentaje = 10m, lineas = [solicitud.lineas[0] with { descuentoPorcentaje = 10m }] },
            HttpStatusCode.BadRequest);

        var fraccionario = new { nombre = "Queso", codigos = new[] { "00999" }, unidad = "kg", precioLista = 8001, tasaIva = 5, activo = true };
        var queso = await Enviar(gerente, HttpMethod.Post, productos, fraccionario, HttpStatusCode.Created);
        var precioQueso = (await Enviar(vendedor, HttpMethod.Post, precios, new
            { carritoId, productoId = queso.GetProperty("id").GetInt64() }, HttpStatusCode.OK)).GetProperty("precioProtegido").GetString();
        var fraccion = await Enviar(vendedor, HttpMethod.Post, calculo, solicitud with
            { lineas = [new { precioProtegido = precioQueso, cantidad = 0.375m, descuentoPorcentaje = 0m }] }, HttpStatusCode.OK);
        Assert.Equal(3000m, fraccion.GetProperty("total").GetDecimal());
        Assert.Equal(-0.375m, fraccion.GetProperty("ajusteRedondeo").GetDecimal());
    }
}

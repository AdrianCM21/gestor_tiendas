using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static GestionTiendas.Integracion.AccesoYPermisosTests;

namespace GestionTiendas.Integracion;

public sealed class CatalogoTests
{
    private const string Raiz = "/api/v1/catalogo";
    private const string ClavePrueba = "clave-f03-pruebas";

    [PostgresFact]
    public async Task F03_01_Catalogo_BuscaCodigosYCompruebaPermisosEImpuestos()
    {
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion, TimeProvider.System);

        // Verificar que una actualización conserva datos creados antes de F03.
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NegocioDbContext>();
            await db.GetService<IMigrator>().MigrateAsync("20261212000000_InicialAcceso");
        }
        using var http = app.CreateClient();
        using var init = await http.PostAsJsonAsync(RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Gerente F03", null, "gerente-f03", ClavePrueba));
        Assert.Equal(HttpStatusCode.Created, init.StatusCode);
        var gerente = (await IniciarSesionAsync(http, "gerente-f03", ClavePrueba)).Token;
        await MigrarAsync(app);
        await MigrarAsync(app);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NegocioDbContext>();
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
            Assert.Equal(1, await db.Usuarios.CountAsync());
        }
        var empleado = await CrearEmpleadoAsync(http, gerente, "Vendedor F03", null);
        await CrearCuentaAsync(http, gerente, empleado.Id, "vendedor-f03", ClavePrueba, RolesAcceso.Vendedor);
        var vendedor = (await IniciarSesionAsync(http, "vendedor-f03", ClavePrueba)).Token;

        var categoria = await Pedir(http, gerente, HttpMethod.Post, "categorias", HttpStatusCode.Created,
            new { nombre = "Lácteos", activo = true });
        var categoriaId = categoria.GetProperty("id").GetInt64();
        var producto = new
        {
            nombre = "Queso", categoriaId, codigos = new[] { "001234", "000772" }, unidad = "kg",
            precioLista = 27000m, tasaIva = 5, activo = true
        };
        var ficha = await Pedir(http, gerente, HttpMethod.Post, "productos", HttpStatusCode.Created, producto);
        var productoId = ficha.GetProperty("id").GetInt64();

        foreach (var codigo in producto.codigos)
        {
            var encontrado = await Pedir(http, vendedor, HttpMethod.Get, $"productos/por-codigo?codigo={codigo}", HttpStatusCode.OK);
            Assert.Equal(productoId, encontrado.GetProperty("id").GetInt64());
            Assert.Equal(5, encontrado.GetProperty("tasaIva").GetInt32());
        }
        Assert.Contains(ficha.GetProperty("codigos").EnumerateArray(), codigo => codigo.GetString() == "001234");
        Assert.Equal("kg", ficha.GetProperty("unidad").GetString());
        Assert.Equal(27_000m, ficha.GetProperty("precioLista").GetDecimal());
        await Pedir(http, gerente, HttpMethod.Post, "productos", HttpStatusCode.Conflict, producto);
        await Pedir(http, gerente, HttpMethod.Put, $"productos/{productoId}", HttpStatusCode.BadRequest,
            producto with { tasaIva = 15 });
        var productoEditado = await Pedir(http, gerente, HttpMethod.Put, $"productos/{productoId}", HttpStatusCode.OK,
            producto with { precioLista = 28500m, codigos = ["001234", "000773"] });
        Assert.Equal(28_500m, productoEditado.GetProperty("precioLista").GetDecimal());
        await Pedir(http, vendedor, HttpMethod.Get, "productos/por-codigo?codigo=000772", HttpStatusCode.NotFound);
        var productosPorCodigo = await Pedir(http, vendedor, HttpMethod.Get, "productos?busqueda=000773", HttpStatusCode.OK);
        Assert.Equal(productoId, Assert.Single(productosPorCodigo.EnumerateArray()).GetProperty("id").GetInt64());
        await Pedir(http, vendedor, HttpMethod.Put, $"productos/{productoId}", HttpStatusCode.Forbidden, producto);
        await Pedir(http, vendedor, HttpMethod.Post, "categorias", HttpStatusCode.Forbidden, new { nombre = "Otra" });

        var cliente = await Pedir(http, vendedor, HttpMethod.Post, "clientes", HttpStatusCode.Created,
            new { nombre = "María F03", telefono = "0971000123", activo = true });
        Assert.Equal(JsonValueKind.Null, cliente.GetProperty("correoElectronico").ValueKind);
        var clienteId = cliente.GetProperty("id").GetInt64();
        var editado = await Pedir(http, vendedor, HttpMethod.Put, $"clientes/{clienteId}", HttpStatusCode.OK,
            new { nombre = "María F03", telefono = "0971000123", correoElectronico = "maria@example.org", activo = true });
        Assert.Equal("0971000123", editado.GetProperty("telefono").GetString());
        var lista = await Pedir(http, gerente, HttpMethod.Get, "clientes?busqueda=0971000123", HttpStatusCode.OK);
        Assert.Equal("maria@example.org", Assert.Single(lista.EnumerateArray()).GetProperty("correoElectronico").GetString());
        await Pedir(http, gerente, HttpMethod.Put, $"clientes/{clienteId}", HttpStatusCode.OK,
            new { nombre = "María F03", correoElectronico = "contacto@example.org", activo = true });
        await Pedir(http, gerente, HttpMethod.Post, "clientes", HttpStatusCode.Created,
            new { nombre = "Cliente por Gerencia", activo = true });

        var proveedor = await Pedir(http, gerente, HttpMethod.Post, "proveedores", HttpStatusCode.Created,
            new { nombre = "Proveedor F03", telefono = "0210099", activo = true });
        Assert.Equal("0210099", proveedor.GetProperty("telefono").GetString());
        var ubicacion = await Pedir(http, gerente, HttpMethod.Post, "ubicaciones", HttpStatusCode.Created,
            new { nombre = "Depósito", codigo = "001", activo = true });
        Assert.Equal("001", ubicacion.GetProperty("codigo").GetString());
        await Pedir(http, vendedor, HttpMethod.Get, "proveedores", HttpStatusCode.Forbidden);
        await Pedir(http, gerente, HttpMethod.Put, $"categorias/{categoriaId}", HttpStatusCode.OK,
            new { nombre = "Lácteos refrigerados", activo = true });
        await Pedir(http, gerente, HttpMethod.Put, $"proveedores/{proveedor.GetProperty("id").GetInt64()}", HttpStatusCode.OK,
            new { nombre = "Proveedor F03", telefono = "0210098", activo = true });
        await Pedir(http, gerente, HttpMethod.Put, $"ubicaciones/{ubicacion.GetProperty("id").GetInt64()}", HttpStatusCode.OK,
            new { nombre = "Depósito Norte", codigo = "001", activo = true });
    }

    [Theory]
    [InlineData("un", 2, true)]
    [InlineData("un", 2.5, false)]
    [InlineData("kg", 0.375, true)]
    [InlineData("l", 0.3759, false)]
    [InlineData("m", 0, false)]
    public void F03_01_ValidaCantidadesSegunUnidad(string unidad, double cantidad, bool esperada) =>
        Assert.Equal(esperada, UnidadesCatalogo.AdmiteCantidad(unidad, (decimal)cantidad));

    private static async Task<JsonElement> Pedir(HttpClient http, string token, HttpMethod metodo, string ruta,
        HttpStatusCode codigo, object? cuerpo = null)
    {
        using var solicitud = CrearRequest(metodo, $"{Raiz}/{ruta}", token, cuerpo);
        using var respuesta = await http.SendAsync(solicitud);
        Assert.Equal(codigo, respuesta.StatusCode);
        return respuesta.IsSuccessStatusCode ? await respuesta.Content.ReadFromJsonAsync<JsonElement>() : default;
    }
}

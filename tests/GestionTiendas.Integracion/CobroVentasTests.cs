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

public sealed class CobroVentasTests
{
    [PostgresFact]
    public async Task F04_Corte2_RegistraCobroUnicoYProtegeLasExistencias()
    {
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion, TimeProvider.System);
        using (var anterior = app.Services.CreateScope())
            await anterior.ServiceProvider.GetRequiredService<NegocioDbContext>().GetService<IMigrator>()
                .MigrateAsync("20261213132649_StockYRecepciones");
        using var http = app.CreateClient();
        const string clave = "clave-cobro-de-prueba";
        using var inicial = await http.PostAsJsonAsync(RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Gerente", null, "gerente", clave));
        Assert.Equal(HttpStatusCode.Created, inicial.StatusCode);
        var gerente = (await IniciarSesionAsync(http, "gerente", clave)).Token;
        var empleado = await CrearEmpleadoAsync(http, gerente, "Vendedor", null);
        await CrearCuentaAsync(http, gerente, empleado.Id, "vendedor", clave, RolesAcceso.Vendedor);
        var vendedor = (await IniciarSesionAsync(http, "vendedor", clave)).Token;

        async Task<(HttpStatusCode Codigo, JsonElement Datos)> Enviar(string token, HttpMethod metodo, string ruta, object? cuerpo)
        {
            using var req = CrearRequest(metodo, "/api/v1/" + ruta, token, cuerpo);
            using var res = await http.SendAsync(req);
            var texto = await res.Content.ReadAsStringAsync();
            return (res.StatusCode, texto.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(texto));
        }
        async Task<JsonElement> Pedir(string token, HttpMethod verbo, string ruta, object? datos, HttpStatusCode esperado)
        {
            var (codigo, respuesta) = await Enviar(token, verbo, ruta, datos);
            Assert.True(codigo == esperado, $"{ruta}: se esperaba {esperado} y llegó {codigo}: {respuesta}");
            return respuesta;
        }
        var ficha = new { nombre = "Arroz", codigos = new[] { "001234" }, unidad = "un", precioLista = 8000, tasaIva = 10, activo = true };
        var productoId = (await Pedir(gerente, HttpMethod.Post, "catalogo/productos", ficha, HttpStatusCode.Created)).GetProperty("id").GetInt64();
        var ubicacionId = (await Pedir(gerente, HttpMethod.Post, "catalogo/ubicaciones", new { nombre = "Principal", codigo = "01", activo = true }, HttpStatusCode.Created)).GetProperty("id").GetInt64();
        var reservaId = (await Pedir(gerente, HttpMethod.Post, "catalogo/ubicaciones", new { nombre = "Reserva", codigo = "02", activo = true }, HttpStatusCode.Created)).GetProperty("id").GetInt64();
        using (var anterior = app.Services.CreateScope())
        {
            var db = anterior.ServiceProvider.GetRequiredService<NegocioDbContext>();
            foreach (var ubicacion in new[] { ubicacionId, reservaId })
            {
                await db.Database.ExecuteSqlAsync($"""
                    INSERT INTO existencia (producto_id, ubicacion_id, cantidad_actual, actualizada_en)
                    VALUES ({productoId}, {ubicacion}, 3, now());
                    WITH ajuste AS (
                        INSERT INTO ajuste_stock (ubicacion_id, registrado_por_id, fecha, motivo, operacion_id)
                        SELECT {ubicacion}, id, now(), 'Inicial en F03', {Guid.NewGuid()}
                        FROM usuario WHERE nombre_usuario = 'gerente'
                        RETURNING id
                    ), detalle AS (
                        INSERT INTO ajuste_detalle (ajuste_id, producto_id, cantidad_delta)
                        SELECT id, {productoId}, 3 FROM ajuste RETURNING id
                    )
                    INSERT INTO movimiento_stock (producto_id, ubicacion_id, cantidad_delta, ocurrido_en, ajuste_detalle_id)
                    SELECT {productoId}, {ubicacion}, 3, now(), id FROM detalle;
                    """);
            }
        }
        await MigrarAsync(app);
        var previos = await Pedir(gerente, HttpMethod.Get, "stock/movimientos", null, HttpStatusCode.OK);
        Assert.Equal(2, previos.EnumerateArray().Count(m => m.GetProperty("referencia").GetString() == "Inicial en F03"));

        var kiosco = Guid.NewGuid();
        await Pedir(gerente, HttpMethod.Put, $"ventas/terminales/{kiosco}", new { ubicacionId }, HttpStatusCode.OK);
        async Task<object> Carrito(decimal cantidad, decimal descuento = 0)
        {
            var carritoId = Guid.NewGuid();
            var precio = await Pedir(vendedor, HttpMethod.Post, "ventas/carritos/precios", new { carritoId, productoId }, HttpStatusCode.OK);
            return new { carritoId, descuentoPorcentaje = descuento, lineas = new[] { new {
                precioProtegido = precio.GetProperty("precioProtegido").GetString(), cantidad, descuentoPorcentaje = 0m } } };
        }

        const string cobro = "ventas/confirmar";
        var solicitud = new { operacionId = Guid.NewGuid(), terminalId = kiosco, carrito = await Carrito(2),
            medio = "efectivo", recibido = 20000m, autorizacion = (object?)null };
        await Pedir(gerente, HttpMethod.Put, $"catalogo/productos/{productoId}", ficha with { precioLista = 9000 }, HttpStatusCode.OK);
        var confirmaciones = await Task.WhenAll(Enviar(vendedor, HttpMethod.Post, cobro, solicitud), Enviar(vendedor, HttpMethod.Post, cobro, solicitud));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Created }, confirmaciones.Select(v => v.Codigo).Order());
        var venta = confirmaciones[0].Datos;
        Assert.Equal(venta.GetProperty("id").GetInt64(), confirmaciones[1].Datos.GetProperty("id").GetInt64());
        Assert.Equal(16000m, venta.GetProperty("total").GetDecimal());
        Assert.Equal(4000m, venta.GetProperty("vuelto").GetDecimal());
        await Pedir(vendedor, HttpMethod.Post, cobro, solicitud with { recibido = 21000m }, HttpStatusCode.Conflict);

        var siguiente1 = solicitud with { operacionId = Guid.NewGuid(), carrito = await Carrito(1) };
        var siguiente2 = solicitud with { operacionId = Guid.NewGuid(), carrito = await Carrito(1) };
        var concurrencia = await Task.WhenAll(Enviar(vendedor, HttpMethod.Post, cobro, siguiente1), Enviar(vendedor, HttpMethod.Post, cobro, siguiente2));
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity }, concurrencia.Select(v => v.Codigo).Order());
        Assert.Equal(9000m, concurrencia.Single(v => v.Codigo == HttpStatusCode.Created).Datos.GetProperty("total").GetDecimal());

        var excepcion = solicitud with { operacionId = Guid.NewGuid(), carrito = await Carrito(1, 11) };
        await Pedir(vendedor, HttpMethod.Post, cobro, excepcion, HttpStatusCode.UnprocessableEntity);
        await Pedir(vendedor, HttpMethod.Post, cobro, excepcion with { autorizacion = new { nombreUsuario = "vendedor", contrasena = clave } }, HttpStatusCode.Forbidden);
        await Pedir(vendedor, HttpMethod.Post, cobro, excepcion with { autorizacion = new { nombreUsuario = "gerente", contrasena = "incorrecta" } }, HttpStatusCode.Forbidden);
        var autorizada = await Pedir(vendedor, HttpMethod.Post, cobro, excepcion with
            { autorizacion = new { nombreUsuario = "gerente", contrasena = clave } }, HttpStatusCode.Created);
        Assert.True(autorizada.GetProperty("autorizoStockNegativo").GetBoolean());
        Assert.True(autorizada.GetProperty("autorizoDescuento").GetBoolean());
        Assert.Equal("gerente", autorizada.GetProperty("autorizadaPor").GetString());

        var stock = await Pedir(gerente, HttpMethod.Get, "stock/existencias", null, HttpStatusCode.OK);
        Assert.Equal(-1m, stock.EnumerateArray().Single(x => x.GetProperty("ubicacionId").GetInt64() == ubicacionId).GetProperty("cantidad").GetDecimal());
        Assert.Equal(3m, stock.EnumerateArray().Single(x => x.GetProperty("ubicacionId").GetInt64() == reservaId).GetProperty("cantidad").GetDecimal());
        var movimientos = await Pedir(gerente, HttpMethod.Get, "stock/movimientos", null, HttpStatusCode.OK);
        Assert.Equal(3, movimientos.EnumerateArray().Count(x => x.GetProperty("origen").GetString() == "Venta"));
        var historial = await Pedir(vendedor, HttpMethod.Get, $"ventas/terminales/{kiosco}/historial", null, HttpStatusCode.OK);
        Assert.Equal(3, historial.GetArrayLength());
        Assert.Equal(16000m, historial.EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == venta.GetProperty("id").GetInt64()).GetProperty("total").GetDecimal());

        var otraTerminal = Guid.NewGuid();
        await Pedir(vendedor, HttpMethod.Put, $"ventas/terminales/{otraTerminal}", new { ubicacionId = reservaId }, HttpStatusCode.Forbidden);
        await Pedir(gerente, HttpMethod.Put, $"ventas/terminales/{otraTerminal}", new { ubicacionId = reservaId }, HttpStatusCode.OK);
        foreach (var medio in new[] { "transferencia", "billetera" })
        {
            var pagada = await Pedir(vendedor, HttpMethod.Post, cobro, new { operacionId = Guid.NewGuid(),
                terminalId = otraTerminal, carrito = await Carrito(1), medio, recibido = (decimal?)null }, HttpStatusCode.Created);
            Assert.Equal(medio, pagada.GetProperty("medio").GetString());
            Assert.Equal(0m, pagada.GetProperty("vuelto").GetDecimal());
        }
    }
}

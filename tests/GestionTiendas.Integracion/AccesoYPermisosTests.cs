using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace GestionTiendas.Integracion;

public sealed class AccesoYPermisosTests
{
    [PostgresFact]
    public async Task F02_01_InicioCierreDesactivacionYExpiracionDeSesion()
    {
        var reloj = new RelojFijo(new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero));
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion, reloj);
        await MigrarAsync(app);
        using var cliente = app.CreateClient();

        // Base vacía requiere gerente inicial.
        var estadoInicial = await cliente.GetFromJsonAsync<EstadoInicialAcceso>(RutasAcceso.EstadoInicial);
        Assert.True(estadoInicial?.RequiereGerenteInicial);

        // Inicializar primer gerente.
        using (var init = await cliente.PostAsJsonAsync(
            RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Ana Gómez", "0981000111", "Ana.Gomez", "ClaveSegura123")))
        {
            Assert.Equal(HttpStatusCode.Created, init.StatusCode);
        }

        // Un segundo intento de inicialización se rechaza.
        using (var segundoInit = await cliente.PostAsJsonAsync(
            RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Otro", null, "otro", "ClaveSegura123")))
        {
            Assert.Equal(HttpStatusCode.Conflict, segundoInit.StatusCode);
        }

        // Contraseña incorrecta falla con 401.
        using (var claveMala = await cliente.PostAsJsonAsync(
            RutasAcceso.IniciarSesion,
            new SolicitudInicioSesion("ana.gomez", "incorrecta")))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, claveMala.StatusCode);
        }

        // Usuario válido inicia sesión y accede a /yo.
        var sesionGerente = await IniciarSesionAsync(cliente, "ANA.GOMEZ", "ClaveSegura123");
        Assert.Equal(RolesAcceso.Gerente, sesionGerente.Usuario.RolCodigo);
        Assert.Contains(Permisos.EmpleadosGestionar, sesionGerente.Usuario.Permisos);

        using (var reqYo = CrearRequest(HttpMethod.Get, RutasAcceso.Yo, sesionGerente.Token))
        using (var respYo = await cliente.SendAsync(reqYo))
        {
            Assert.Equal(HttpStatusCode.OK, respYo.StatusCode);
        }

        // Cerrar sesión invalida inmediatamente el token.
        using (var reqCerrar = CrearRequest(HttpMethod.Post, RutasAcceso.CerrarSesion, sesionGerente.Token))
        using (var respCerrar = await cliente.SendAsync(reqCerrar))
        {
            Assert.Equal(HttpStatusCode.NoContent, respCerrar.StatusCode);
        }

        using (var reqTrasCerrar = CrearRequest(HttpMethod.Get, RutasAcceso.Yo, sesionGerente.Token))
        using (var respTrasCerrar = await cliente.SendAsync(reqTrasCerrar))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, respTrasCerrar.StatusCode);
        }

        // Gerente crea un vendedor, vendedor inicia sesión y luego su cuenta se desactiva.
        var nuevaSesionGerente = await IniciarSesionAsync(cliente, "ana.gomez", "ClaveSegura123");
        var empleado = await CrearEmpleadoAsync(cliente, nuevaSesionGerente.Token, "Carlos Ruiz", "0982000222");
        await CrearCuentaAsync(cliente, nuevaSesionGerente.Token, empleado.Id, "carlos", "Vendedor123", RolesAcceso.Vendedor);

        var sesionVendedor = await IniciarSesionAsync(cliente, "carlos", "Vendedor123");

        using (var reqDesactivar = CrearRequest(
            HttpMethod.Put,
            RutasAcceso.CuentaEmpleado(empleado.Id),
            nuevaSesionGerente.Token,
            new SolicitudActualizarCuenta(RolesAcceso.Vendedor, Activo: false, NuevaContrasena: null)))
        using (var respDesactivar = await cliente.SendAsync(reqDesactivar))
        {
            Assert.Equal(HttpStatusCode.OK, respDesactivar.StatusCode);
        }

        // La sesión previa del vendedor queda revocada y no puede volver a iniciar sesión.
        using (var reqVendedorRevocado = CrearRequest(HttpMethod.Get, RutasAcceso.Yo, sesionVendedor.Token))
        using (var respVendedorRevocado = await cliente.SendAsync(reqVendedorRevocado))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, respVendedorRevocado.StatusCode);
        }

        using (var loginDesactivado = await cliente.PostAsJsonAsync(
            RutasAcceso.IniciarSesion,
            new SolicitudInicioSesion("carlos", "Vendedor123")))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, loginDesactivado.StatusCode);
        }

        // Al avanzar el reloj 13 horas, la sesión del gerente expira.
        reloj.Avanzar(TimeSpan.FromHours(13));
        using (var reqExpirada = CrearRequest(HttpMethod.Get, RutasAcceso.Yo, nuevaSesionGerente.Token))
        using (var respExpirada = await cliente.SendAsync(reqExpirada))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, respExpirada.StatusCode);
        }
    }

    [PostgresFact]
    public async Task F02_02_PermisosD02_GerenteOperaYVendedorEsRechazadoSinModificarDatos()
    {
        var reloj = new RelojFijo(new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero));
        await using var postgres = new PostgresTemporal();
        await postgres.PrepararAsync();
        await postgres.IniciarAsync();
        using var app = CrearServicio(postgres.Conexion, reloj);
        await MigrarAsync(app);
        using var cliente = app.CreateClient();

        using (var init = await cliente.PostAsJsonAsync(
            RutasAcceso.Inicializar,
            new SolicitudInicializarGerente("Gerente Prueba", "0981111111", "gerente", "ClaveSegura123")))
        {
            Assert.Equal(HttpStatusCode.Created, init.StatusCode);
        }

        var sesionGerente = await IniciarSesionAsync(cliente, "gerente", "ClaveSegura123");

        // Gerente crea empleado y cuenta de vendedor; el teléfono conserva el cero inicial.
        var empleadoVendedor = await CrearEmpleadoAsync(cliente, sesionGerente.Token, "María López", "0971123456");
        Assert.Equal("0971123456", empleadoVendedor.Telefono);

        var conCuenta = await CrearCuentaAsync(
            cliente,
            sesionGerente.Token,
            empleadoVendedor.Id,
            "maria",
            "ClaveVendedor1",
            RolesAcceso.Vendedor);
        Assert.Equal(RolesAcceso.Vendedor, conCuenta.Cuenta?.RolCodigo);

        // El vendedor inicia sesión y recibe solo sus permisos de D02-1.
        var sesionVendedor = await IniciarSesionAsync(cliente, "maria", "ClaveVendedor1");
        Assert.Contains(Permisos.VentasCrear, sesionVendedor.Usuario.Permisos);
        Assert.DoesNotContain(Permisos.EmpleadosGestionar, sesionVendedor.Usuario.Permisos);
        Assert.DoesNotContain(Permisos.SalariosGestionar, sesionVendedor.Usuario.Permisos);

        // El vendedor llama directamente a endpoints reservados a Gerencia: todos deben responder 403.
        using (var reqListar = CrearRequest(HttpMethod.Get, RutasAcceso.Empleados, sesionVendedor.Token))
        using (var respListar = await cliente.SendAsync(reqListar))
        {
            Assert.Equal(HttpStatusCode.Forbidden, respListar.StatusCode);
        }

        using (var reqCrear = CrearRequest(
            HttpMethod.Post,
            RutasAcceso.Empleados,
            sesionVendedor.Token,
            new SolicitudCrearEmpleado("Intruso", "0999000000")))
        using (var respCrear = await cliente.SendAsync(reqCrear))
        {
            Assert.Equal(HttpStatusCode.Forbidden, respCrear.StatusCode);
        }

        using (var reqEditar = CrearRequest(
            HttpMethod.Put,
            RutasAcceso.Empleado(empleadoVendedor.Id),
            sesionVendedor.Token,
            new SolicitudActualizarEmpleado("Modificado", "0999000000", true)))
        using (var respEditar = await cliente.SendAsync(reqEditar))
        {
            Assert.Equal(HttpStatusCode.Forbidden, respEditar.StatusCode);
        }

        // Confirmamos en PostgreSQL que los datos quedaron intactos.
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NegocioDbContext>();
        var totalEmpleados = await db.Empleados.CountAsync();
        var maria = await db.Empleados.SingleAsync(e => e.Id == empleadoVendedor.Id);
        Assert.Equal(2, totalEmpleados);
        Assert.Equal("María López", maria.Nombre);
        Assert.Equal("0971123456", maria.Telefono);
    }

    internal static WebApplicationFactory<Program> CrearServicio(string conexion, TimeProvider reloj)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:GestionTiendas", conexion);
            host.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(reloj);
            });
        });
    }

    internal static async Task MigrarAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NegocioDbContext>();
        await db.Database.MigrateAsync();
    }

    internal static async Task<RespuestaInicioSesion> IniciarSesionAsync(
        HttpClient cliente,
        string usuario,
        string contrasena)
    {
        using var resp = await cliente.PostAsJsonAsync(
            RutasAcceso.IniciarSesion,
            new SolicitudInicioSesion(usuario, contrasena));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var datos = await resp.Content.ReadFromJsonAsync<RespuestaInicioSesion>();
        Assert.NotNull(datos);
        return datos;
    }

    internal static async Task<EmpleadoResumen> CrearEmpleadoAsync(
        HttpClient cliente,
        string token,
        string nombre,
        string? telefono)
    {
        using var req = CrearRequest(
            HttpMethod.Post,
            RutasAcceso.Empleados,
            token,
            new SolicitudCrearEmpleado(nombre, telefono));
        using var resp = await cliente.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var datos = await resp.Content.ReadFromJsonAsync<EmpleadoResumen>();
        Assert.NotNull(datos);
        return datos;
    }

    internal static async Task<EmpleadoResumen> CrearCuentaAsync(
        HttpClient cliente,
        string token,
        int empleadoId,
        string nombreUsuario,
        string contrasena,
        string rolCodigo)
    {
        using var req = CrearRequest(
            HttpMethod.Post,
            RutasAcceso.CuentaEmpleado(empleadoId),
            token,
            new SolicitudCrearCuenta(nombreUsuario, contrasena, rolCodigo));
        using var resp = await cliente.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var datos = await resp.Content.ReadFromJsonAsync<EmpleadoResumen>();
        Assert.NotNull(datos);
        return datos;
    }

    internal static HttpRequestMessage CrearRequest(
        HttpMethod metodo,
        string ruta,
        string token,
        object? cuerpo = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (cuerpo is not null)
        {
            req.Content = JsonContent.Create(cuerpo);
        }

        return req;
    }

    private sealed class RelojFijo(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset actual = inicio;

        public override DateTimeOffset GetUtcNow() => actual;

        public void Avanzar(TimeSpan incremento) => actual = actual.Add(incremento);
    }
}


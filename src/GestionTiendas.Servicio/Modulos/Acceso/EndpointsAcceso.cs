using System.Security.Claims;
using GestionTiendas.Contratos.Acceso;

namespace GestionTiendas.Servicio.Modulos.Acceso;

public static class EndpointsAcceso
{
    public static void MapEndpointsAcceso(this IEndpointRouteBuilder app)
    {
        app.MapGet(RutasAcceso.EstadoInicial, async (ServicioAcceso servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ObtenerEstadoInicialAsync(ct)))
            .AllowAnonymous();

        app.MapPost(RutasAcceso.Inicializar, async (
            SolicitudInicializarGerente solicitud,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            var resultado = await servicio.InicializarGerenteAsync(solicitud, ct);
            return resultado.ComoRespuesta();
        }).AllowAnonymous();

        app.MapPost(RutasAcceso.IniciarSesion, async (
            SolicitudInicioSesion solicitud,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            var resultado = await servicio.IniciarSesionAsync(solicitud, ct);
            return resultado.ComoRespuesta();
        }).AllowAnonymous();

        app.MapPost(RutasAcceso.CerrarSesion, async (
            ClaimsPrincipal usuario,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            if (int.TryParse(usuario.FindFirstValue(AutenticacionSesion.ClaimSesionId), out var sesionId))
            {
                await servicio.CerrarSesionAsync(sesionId, ct);
            }

            return Results.NoContent();
        }).RequireAuthorization();

        app.MapGet(RutasAcceso.Yo, async (
            ClaimsPrincipal usuario,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            if (!int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
            {
                return Results.Unauthorized();
            }

            var perfil = await servicio.ObtenerPerfilAsync(usuarioId, ct);
            return perfil is null ? Results.Unauthorized() : Results.Ok(perfil);
        }).RequireAuthorization();

        var empleados = app.MapGroup(RutasAcceso.Empleados)
            .RequireAuthorization(Permisos.EmpleadosGestionar);

        empleados.MapGet(string.Empty, async (ServicioAcceso servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ListarEmpleadosAsync(ct)));

        empleados.MapPost(string.Empty, async (
            SolicitudCrearEmpleado solicitud,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            var resultado = await servicio.CrearEmpleadoAsync(solicitud, ct);
            return resultado.ComoRespuesta();
        });

        empleados.MapPut("/{id:int}", async (
            int id,
            SolicitudActualizarEmpleado solicitud,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            var resultado = await servicio.ActualizarEmpleadoAsync(id, solicitud, ct);
            return resultado.ComoRespuesta();
        });

        empleados.MapPost("/{id:int}/cuenta", async (
            int id,
            SolicitudCrearCuenta solicitud,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            var resultado = await servicio.CrearCuentaAsync(id, solicitud, ct);
            return resultado.ComoRespuesta();
        });

        empleados.MapPut("/{id:int}/cuenta", async (
            int id,
            SolicitudActualizarCuenta solicitud,
            ServicioAcceso servicio,
            CancellationToken ct) =>
        {
            var resultado = await servicio.ActualizarCuentaAsync(id, solicitud, ct);
            return resultado.ComoRespuesta();
        });
    }

}


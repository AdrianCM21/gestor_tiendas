using System.Security.Claims;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Ventas;
using GestionTiendas.Servicio.Modulos.Acceso;

namespace GestionTiendas.Servicio.Modulos.Ventas;

internal static class EndpointsVentas
{
    internal static void MapEndpointsVentas(this IEndpointRouteBuilder app)
    {
        app.MapPost(RutasVentas.PreciosCarrito,
                async (SolicitudPrecioCarrito solicitud, ClaimsPrincipal usuario, ServicioCarrito servicio, CancellationToken ct) =>
                    usuario.FindFirstValue(AutenticacionSesion.ClaimSesionId) is { } sesion
                        ? (await servicio.CotizarAsync(solicitud, sesion, ct)).ComoRespuesta()
                        : Results.Unauthorized())
            .RequireAuthorization(Permisos.VentasCrear);

        app.MapPost(RutasVentas.CalculoCarrito,
                (SolicitudCalculoCarrito solicitud, ClaimsPrincipal usuario, ServicioCarrito servicio) =>
                    usuario.FindFirstValue(AutenticacionSesion.ClaimSesionId) is { } sesion
                        ? servicio.Calcular(solicitud, sesion, usuario.IsInRole(RolesAcceso.Gerente)).ComoRespuesta()
                        : Results.Unauthorized())
            .RequireAuthorization(Permisos.VentasCrear);

        app.MapGet(RutasVentas.Terminales + "/{terminalId:guid}",
                async (Guid terminalId, ServicioCobro servicio, CancellationToken ct) =>
                    (await servicio.ObtenerTerminalAsync(terminalId, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.VentasCrear);

        app.MapPut(RutasVentas.Terminales + "/{terminalId:guid}",
                async (Guid terminalId, AsignarTerminal solicitud, ServicioCobro servicio, CancellationToken ct) =>
                    (await servicio.AsignarTerminalAsync(terminalId, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.EmpleadosGestionar);

        app.MapGet(RutasVentas.Terminales + "/{terminalId:guid}/historial",
                async (Guid terminalId, int? pagina, ClaimsPrincipal usuario, ServicioCobro servicio, CancellationToken ct) =>
                    int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                        ? Results.Ok(await servicio.HistorialAsync(terminalId, id, usuario.IsInRole(RolesAcceso.Gerente), pagina, ct))
                        : Results.Unauthorized())
            .RequireAuthorization(Permisos.VentasCrear);

        app.MapPost(RutasVentas.Confirmar,
                async (SolicitudConfirmarVenta solicitud, ClaimsPrincipal usuario, ServicioCobro servicio, CancellationToken ct) =>
                    usuario.FindFirstValue(AutenticacionSesion.ClaimSesionId) is { } sesion
                    && int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                    && int.TryParse(usuario.FindFirstValue(AutenticacionSesion.ClaimEmpleadoId), out var empleado)
                    && usuario.Identity?.Name is { } operador
                        ? (await servicio.ConfirmarAsync(solicitud, sesion, id, empleado, operador,
                            usuario.IsInRole(RolesAcceso.Gerente), ct)).ComoRespuesta()
                        : Results.Unauthorized())
            .RequireAuthorization(Permisos.VentasCrear);
    }
}

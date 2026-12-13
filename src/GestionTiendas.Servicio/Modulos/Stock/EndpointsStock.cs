using System.Security.Claims;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Stock;

namespace GestionTiendas.Servicio.Modulos.Stock;

internal static class EndpointsStock
{
    internal static void MapEndpointsStock(this IEndpointRouteBuilder app)
    {
        app.MapGet(RutasStock.Ubicaciones, async (ServicioStock s, CancellationToken ct) =>
            Results.Ok(await s.UbicacionesAsync(ct))).RequireAuthorization(Permisos.StockConsultar);
        app.MapGet(RutasStock.Existencias, async (long? ubicacionId, ServicioStock s, CancellationToken ct) =>
            Results.Ok(await s.ExistenciasAsync(ubicacionId, ct))).RequireAuthorization(Permisos.StockConsultar);
        app.MapGet(RutasStock.Movimientos, async (long? ubicacionId, int? pagina, ServicioStock s, CancellationToken ct) =>
            Results.Ok(await s.MovimientosAsync(ubicacionId, pagina, ct))).RequireAuthorization(Permisos.StockConsultar);
        app.MapGet(RutasStock.Recepciones, async (long? ubicacionId, int? pagina, ServicioStock s, CancellationToken ct) =>
            Results.Ok(await s.RecepcionesAsync(ubicacionId, pagina, ct))).RequireAuthorization(Permisos.ComprasRegistrar);
        app.MapPost(RutasStock.Recepciones, async (SolicitudRecepcion solicitud, ClaimsPrincipal usuario, ServicioStock s, CancellationToken ct) =>
            int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? (await s.RecibirAsync(solicitud, id, ct)).ComoRespuesta() : Results.Unauthorized())
            .RequireAuthorization(Permisos.ComprasRegistrar);
        app.MapPost(RutasStock.Ajustes, async (SolicitudAjuste solicitud, ClaimsPrincipal usuario, ServicioStock s, CancellationToken ct) =>
            int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? (await s.AjustarAsync(solicitud, id, ct)).ComoRespuesta() : Results.Unauthorized())
            .RequireAuthorization(Permisos.StockAjustar);
    }
}

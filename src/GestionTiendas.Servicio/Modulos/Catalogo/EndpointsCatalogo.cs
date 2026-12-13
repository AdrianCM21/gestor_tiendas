using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Catalogo;

namespace GestionTiendas.Servicio.Modulos.Catalogo;

internal static class EndpointsCatalogo
{
    internal static void MapEndpointsCatalogo(this IEndpointRouteBuilder app)
    {
        var productos = app.MapGroup(RutasCatalogo.Productos).RequireAuthorization(Permisos.StockConsultar);
        productos.MapGet("", async (string? busqueda, ServicioCatalogo servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ListarProductosAsync(busqueda, ct)));
        productos.MapGet("/por-codigo", async (string codigo, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.BuscarCodigoAsync(codigo, ct)).ComoRespuesta());
        productos.MapPost("", async (SolicitudProducto solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarProductoAsync(null, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.CatalogoGestionar);
        productos.MapPut("/{id:long}", async (long id, SolicitudProducto solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarProductoAsync(id, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.CatalogoGestionar);

        var categorias = app.MapGroup(RutasCatalogo.Categorias).RequireAuthorization(Permisos.StockConsultar);
        categorias.MapGet("", async (string? busqueda, ServicioCatalogo servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ListarCategoriasAsync(busqueda, ct)));
        categorias.MapPost("", async (SolicitudCategoria solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarCategoriaAsync(null, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.CatalogoGestionar);
        categorias.MapPut("/{id:long}", async (long id, SolicitudCategoria solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarCategoriaAsync(id, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.CatalogoGestionar);

        var clientes = app.MapGroup(RutasCatalogo.Clientes).RequireAuthorization(Permisos.ClientesConsultar);
        clientes.MapGet("", async (string? busqueda, ServicioCatalogo servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ListarClientesAsync(busqueda, ct)));
        clientes.MapPost("", async (SolicitudCliente solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarClienteAsync(null, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.ClientesGestionar);
        clientes.MapPut("/{id:long}", async (long id, SolicitudCliente solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarClienteAsync(id, solicitud, ct)).ComoRespuesta())
            .RequireAuthorization(Permisos.ClientesGestionar);

        var proveedores = app.MapGroup(RutasCatalogo.Proveedores).RequireAuthorization(Permisos.CatalogoGestionar);
        proveedores.MapGet("", async (string? busqueda, ServicioCatalogo servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ListarProveedoresAsync(busqueda, ct)));
        proveedores.MapPost("", async (SolicitudProveedor solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarProveedorAsync(null, solicitud, ct)).ComoRespuesta());
        proveedores.MapPut("/{id:long}", async (long id, SolicitudProveedor solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarProveedorAsync(id, solicitud, ct)).ComoRespuesta());

        var ubicaciones = app.MapGroup(RutasCatalogo.Ubicaciones).RequireAuthorization(Permisos.CatalogoGestionar);
        ubicaciones.MapGet("", async (string? busqueda, ServicioCatalogo servicio, CancellationToken ct) =>
            Results.Ok(await servicio.ListarUbicacionesAsync(busqueda, ct)));
        ubicaciones.MapPost("", async (SolicitudUbicacion solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarUbicacionAsync(null, solicitud, ct)).ComoRespuesta());
        ubicaciones.MapPut("/{id:long}", async (long id, SolicitudUbicacion solicitud, ServicioCatalogo servicio, CancellationToken ct) =>
            (await servicio.GuardarUbicacionAsync(id, solicitud, ct)).ComoRespuesta());
    }
}

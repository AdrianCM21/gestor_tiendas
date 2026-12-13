namespace GestionTiendas.Contratos.Stock;

public static class RutasStock
{
    public const int TamanoPagina = 100;
    public const int UltimaPagina = int.MaxValue / TamanoPagina;
    public const string Base = "/api/v1/stock";
    public const string Existencias = Base + "/existencias";
    public const string Movimientos = Base + "/movimientos";
    public const string Ubicaciones = Base + "/ubicaciones";
    public const string Recepciones = Base + "/recepciones";
    public const string Ajustes = Base + "/ajustes";
}

public sealed record LineaRecepcion(long ProductoId, decimal Cantidad, decimal CostoUnitario);
public sealed record LineaAjuste(long ProductoId, decimal CantidadDelta);
public sealed record SolicitudRecepcion(Guid OperacionId, long UbicacionId, long ProveedorId,
    string? DocumentoProveedor, IReadOnlyList<LineaRecepcion> Lineas);
public sealed record SolicitudAjuste(Guid OperacionId, long UbicacionId, string Motivo, IReadOnlyList<LineaAjuste> Lineas);

public sealed record SaldoStock(long ProductoId, string Producto, long UbicacionId, string Ubicacion,
    string Unidad, decimal Cantidad);
public sealed record MovimientoInventario(long Id, string Producto, string Ubicacion, string Unidad,
    decimal CantidadDelta, DateTimeOffset Fecha, string Origen, long OrigenId, string Referencia, string RegistradoPor);
public sealed record DetalleRecepcion(long ProductoId, string Producto, string Unidad, decimal Cantidad, decimal CostoUnitario);
public sealed record RecepcionRegistrada(long Id, long ProveedorId, string Proveedor, long UbicacionId, string Ubicacion,
    string? DocumentoProveedor, DateTimeOffset Fecha, IReadOnlyList<DetalleRecepcion> Lineas);
public sealed record AjusteRegistrado(long Id);

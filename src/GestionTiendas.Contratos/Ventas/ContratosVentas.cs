namespace GestionTiendas.Contratos.Ventas;

public static class RutasVentas
{
    public const string PreciosCarrito = "/api/v1/ventas/carritos/precios";
    public const string CalculoCarrito = "/api/v1/ventas/carritos/calculo";
    public const string Confirmar = "/api/v1/ventas/confirmar";
    public const string Terminales = "/api/v1/ventas/terminales";
}

public sealed record SolicitudPrecioCarrito(Guid CarritoId, long ProductoId);

public sealed record PrecioEnCarrito(long ProductoId, string Nombre, string Unidad, decimal PrecioUnitario, int TasaIva,
    string PrecioProtegido);

public sealed record LineaParaCalculo(string PrecioProtegido, decimal Cantidad, decimal DescuentoPorcentaje);

public sealed record SolicitudCalculoCarrito(Guid CarritoId, IReadOnlyList<LineaParaCalculo> Lineas, decimal DescuentoPorcentaje);

public sealed record LineaCalculada(long ProductoId, string Nombre, string Unidad, decimal PrecioUnitario, int TasaIva,
    decimal Cantidad, decimal Importe, decimal Descuento = 0, decimal Iva = 0);

public sealed record CarritoCalculado(IReadOnlyList<LineaCalculada> Lineas, decimal Subtotal, decimal Descuento, decimal Iva,
    decimal AjusteRedondeo, decimal Total, decimal TopeDescuentoVendedor, bool RequiereAutorizacionDescuento);

public static class MediosContado
{
    public const string Efectivo = "efectivo";
    public const string Transferencia = "transferencia";
    public const string Billetera = "billetera";
}

public sealed record AsignarTerminal(long UbicacionId);
public sealed record TerminalVentas(Guid Id, long UbicacionId, string Nombre, string Codigo, bool Activa);
public sealed record CredencialesGerente(string NombreUsuario, string Contrasena);
public sealed record SolicitudConfirmarVenta(Guid OperacionId, Guid TerminalId, SolicitudCalculoCarrito Carrito, string Medio,
    decimal? Recibido, CredencialesGerente? Autorizacion = null);

public sealed record DetalleVentaConfirmada(string Producto, string Unidad, decimal Cantidad, decimal PrecioUnitario,
    int TasaIva, decimal Descuento, decimal Iva, decimal Importe);

public sealed record VentaConfirmada(long Id, DateTimeOffset Fecha, string Ubicacion, string Operador, string Medio,
    decimal? Recibido, decimal Vuelto, decimal Subtotal, decimal Descuento, decimal Iva, decimal AjusteRedondeo,
    decimal Total, string? AutorizadaPor, bool AutorizoStockNegativo, bool AutorizoDescuento,
    IReadOnlyList<DetalleVentaConfirmada> Lineas);

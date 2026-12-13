using GestionTiendas.Servicio.Modulos.Catalogo;

namespace GestionTiendas.Servicio.Modulos.Ventas;

internal sealed class TerminalVenta
{
    public Guid Id { get; set; }
    public long UbicacionId { get; set; }
    public UbicacionStock Ubicacion { get; set; } = null!;
}

internal sealed class Venta
{
    public long Id { get; set; }
    public Guid OperacionId { get; set; }
    public string HuellaSolicitud { get; set; } = "";
    public Guid TerminalId { get; set; }
    public long UbicacionId { get; set; }
    public string UbicacionNombre { get; set; } = "";
    public int RegistradaPorId { get; set; }
    public int VendedorId { get; set; }
    public string Operador { get; set; } = "";
    public int? AutorizadaPorId { get; set; }
    public string? AutorizadaPor { get; set; }
    public bool AutorizoStockNegativo { get; set; }
    public bool AutorizoDescuento { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Iva { get; set; }
    public decimal AjusteRedondeo { get; set; }
    public decimal Total { get; set; }
    public PagoVenta Pago { get; set; } = null!;
    public List<VentaDetalle> Lineas { get; set; } = [];
}

internal sealed class VentaDetalle
{
    public long Id { get; set; }
    public long VentaId { get; set; }
    public Venta Venta { get; set; } = null!;
    public long ProductoId { get; set; }
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public int TasaIva { get; set; }
    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Descuento { get; set; }
    public decimal Iva { get; set; }
    public decimal Importe { get; set; }
}

internal sealed class PagoVenta
{
    public long VentaId { get; set; }
    public string Medio { get; set; } = "";
    public decimal Importe { get; set; }
    public decimal? Recibido { get; set; }
}

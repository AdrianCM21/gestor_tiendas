using GestionTiendas.Servicio.Modulos.Acceso;
using GestionTiendas.Servicio.Modulos.Catalogo;
using GestionTiendas.Servicio.Modulos.Ventas;

namespace GestionTiendas.Servicio.Modulos.Stock;

internal sealed class Existencia
{
    public long ProductoId { get; set; }
    public long UbicacionId { get; set; }
    public decimal CantidadActual { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
    public Producto Producto { get; set; } = null!;
    public UbicacionStock Ubicacion { get; set; } = null!;
}

internal sealed class Recepcion
{
    public long Id { get; set; }
    public Guid OperacionId { get; set; }
    public long ProveedorId { get; set; }
    public long UbicacionId { get; set; }
    public int RegistradaPorId { get; set; }
    public string? DocumentoProveedor { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public Usuario RegistradaPor { get; set; } = null!;
    public Proveedor Proveedor { get; set; } = null!;
    public UbicacionStock Ubicacion { get; set; } = null!;
    public List<RecepcionDetalle> Lineas { get; } = [];
}

internal sealed class RecepcionDetalle
{
    public long Id { get; set; }
    public long RecepcionId { get; set; }
    public Recepcion Recepcion { get; set; } = null!;
    public long ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
    public decimal Cantidad { get; set; }
    public decimal CostoUnitario { get; set; }
}

internal sealed class AjusteStock
{
    public long Id { get; set; }
    public Guid OperacionId { get; set; }
    public long UbicacionId { get; set; }
    public int RegistradoPorId { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public Usuario RegistradoPor { get; set; } = null!;
    public UbicacionStock Ubicacion { get; set; } = null!;
    public List<AjusteDetalle> Lineas { get; } = [];
}

internal sealed class AjusteDetalle
{
    public long Id { get; set; }
    public long AjusteId { get; set; }
    public AjusteStock Ajuste { get; set; } = null!;
    public long ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
    public decimal CantidadDelta { get; set; }
}

internal sealed class MovimientoStock
{
    public long Id { get; set; }
    public long ProductoId { get; set; }
    public long UbicacionId { get; set; }
    public long? RecepcionDetalleId { get; set; }
    public long? AjusteDetalleId { get; set; }
    public long? VentaDetalleId { get; set; }
    public decimal CantidadDelta { get; set; }
    public DateTimeOffset OcurridoEn { get; set; }
    public Existencia Existencia { get; set; } = null!;
    public RecepcionDetalle? RecepcionDetalle { get; set; }
    public AjusteDetalle? AjusteDetalle { get; set; }
    public VentaDetalle? VentaDetalle { get; set; }
}

using GestionTiendas.Servicio.Modulos.Acceso;
using GestionTiendas.Servicio.Modulos.Catalogo;
using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Modulos.Ventas;

internal static class MapeoVentas
{
    internal static void ConfigurarVentas(this ModelBuilder modelo)
    {
        modelo.Entity<TerminalVenta>(e =>
        {
            e.ToTable("terminal_venta");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.UbicacionId).HasColumnName("ubicacion_id");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.Ubicacion).WithMany().HasForeignKey(x => x.UbicacionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Venta>(e =>
        {
            e.ToTable("venta");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.OperacionId).HasColumnName("operacion_id");
            e.Property(x => x.HuellaSolicitud).HasColumnName("huella_solicitud").HasMaxLength(64);
            e.Property(x => x.TerminalId).HasColumnName("terminal_id");
            e.Property(x => x.UbicacionId).HasColumnName("ubicacion_id");
            e.Property(x => x.UbicacionNombre).HasColumnName("ubicacion_nombre").HasMaxLength(120);
            e.Property(x => x.RegistradaPorId).HasColumnName("registrada_por_id");
            e.Property(x => x.VendedorId).HasColumnName("vendedor_id");
            e.Property(x => x.Operador).HasColumnName("operador").HasMaxLength(64);
            e.Property(x => x.AutorizadaPorId).HasColumnName("autorizada_por_id");
            e.Property(x => x.AutorizadaPor).HasColumnName("autorizada_por").HasMaxLength(64);
            e.Property(x => x.AutorizoStockNegativo).HasColumnName("autorizo_stock_negativo");
            e.Property(x => x.AutorizoDescuento).HasColumnName("autorizo_descuento");
            e.Property(x => x.Fecha).HasColumnName("fecha");
            e.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(30, 10);
            e.Property(x => x.Descuento).HasColumnName("descuento").HasPrecision(30, 10);
            e.Property(x => x.Iva).HasColumnName("iva").HasPrecision(18, 0);
            e.Property(x => x.AjusteRedondeo).HasColumnName("ajuste_redondeo").HasPrecision(30, 10);
            e.Property(x => x.Total).HasColumnName("total").HasPrecision(18, 0);
            e.HasIndex(x => x.OperacionId).IsUnique();
            e.HasIndex(x => new { x.TerminalId, x.Id });
            e.HasOne<TerminalVenta>().WithMany().HasForeignKey(x => x.TerminalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<UbicacionStock>().WithMany().HasForeignKey(x => x.UbicacionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.RegistradaPorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AutorizadaPorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Empleado>().WithMany().HasForeignKey(x => x.VendedorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Pago).WithOne().HasForeignKey<PagoVenta>(x => x.VentaId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<VentaDetalle>(e =>
        {
            e.ToTable("venta_detalle");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.VentaId).HasColumnName("venta_id");
            e.Property(x => x.ProductoId).HasColumnName("producto_id");
            e.Property(x => x.Producto).HasColumnName("producto").HasMaxLength(120);
            e.Property(x => x.Unidad).HasColumnName("unidad").HasMaxLength(12);
            e.Property(x => x.TasaIva).HasColumnName("tasa_iva");
            e.Property(x => x.Cantidad).HasColumnName("cantidad").HasPrecision(18, 3);
            e.Property(x => x.PrecioUnitario).HasColumnName("precio_unitario").HasPrecision(18, 0);
            e.Property(x => x.Descuento).HasColumnName("descuento").HasPrecision(30, 10);
            e.Property(x => x.Iva).HasColumnName("iva").HasPrecision(30, 10);
            e.Property(x => x.Importe).HasColumnName("importe").HasPrecision(30, 10);
            e.HasOne(x => x.Venta).WithMany(x => x.Lineas).HasForeignKey(x => x.VentaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Producto>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<PagoVenta>(e =>
        {
            e.ToTable("pago_venta");
            e.HasKey(x => x.VentaId);
            e.Property(x => x.VentaId).HasColumnName("venta_id");
            e.Property(x => x.Medio).HasColumnName("medio").HasMaxLength(24);
            e.Property(x => x.Importe).HasColumnName("importe").HasPrecision(18, 0);
            e.Property(x => x.Recibido).HasColumnName("recibido").HasPrecision(18, 0);
        });
    }
}

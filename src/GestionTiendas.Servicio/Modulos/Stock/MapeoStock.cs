using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Modulos.Stock;

internal static class MapeoStock
{
    internal static void ConfigurarStock(this ModelBuilder modelo)
    {
        modelo.Entity<Existencia>(e =>
        {
            e.ToTable("existencia");
            e.HasKey(x => new { x.ProductoId, x.UbicacionId });
            e.Property(x => x.ProductoId).HasColumnName("producto_id");
            e.Property(x => x.UbicacionId).HasColumnName("ubicacion_id");
            e.Property(x => x.CantidadActual).HasColumnName("cantidad_actual").HasPrecision(18, 3);
            e.Property(x => x.ActualizadaEn).HasColumnName("actualizada_en");
            e.HasOne(x => x.Producto).WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Ubicacion).WithMany().HasForeignKey(x => x.UbicacionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Recepcion>(e =>
        {
            e.ToTable("recepcion");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.OperacionId).HasColumnName("operacion_id");
            e.Property(x => x.ProveedorId).HasColumnName("proveedor_id");
            e.Property(x => x.UbicacionId).HasColumnName("ubicacion_id");
            e.Property(x => x.RegistradaPorId).HasColumnName("registrada_por_id");
            e.Property(x => x.DocumentoProveedor).HasColumnName("documento_proveedor").HasMaxLength(80);
            e.Property(x => x.Fecha).HasColumnName("fecha");
            e.HasOne(x => x.Proveedor).WithMany().HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Ubicacion).WithMany().HasForeignKey(x => x.UbicacionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RegistradaPor).WithMany().HasForeignKey(x => x.RegistradaPorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OperacionId).IsUnique().HasDatabaseName("uq_recepcion_operacion_id");
        });

        modelo.Entity<RecepcionDetalle>(e =>
        {
            e.ToTable("recepcion_detalle", t =>
            {
                t.HasCheckConstraint("ck_recepcion_detalle_cantidad", "cantidad > 0");
                t.HasCheckConstraint("ck_recepcion_detalle_costo", "costo_unitario >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.RecepcionId).HasColumnName("recepcion_id");
            e.Property(x => x.ProductoId).HasColumnName("producto_id");
            e.Property(x => x.Cantidad).HasColumnName("cantidad").HasPrecision(18, 3);
            e.Property(x => x.CostoUnitario).HasColumnName("costo_unitario").HasPrecision(18, 3);
            e.HasOne(x => x.Producto).WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Recepcion).WithMany(x => x.Lineas).HasForeignKey(x => x.RecepcionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<AjusteStock>(e =>
        {
            e.ToTable("ajuste_stock");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.OperacionId).HasColumnName("operacion_id");
            e.Property(x => x.UbicacionId).HasColumnName("ubicacion_id");
            e.Property(x => x.RegistradoPorId).HasColumnName("registrado_por_id");
            e.Property(x => x.Fecha).HasColumnName("fecha");
            e.Property(x => x.Motivo).HasColumnName("motivo").HasMaxLength(240);
            e.HasOne(x => x.Ubicacion).WithMany().HasForeignKey(x => x.UbicacionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RegistradoPor).WithMany().HasForeignKey(x => x.RegistradoPorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OperacionId).IsUnique().HasDatabaseName("uq_ajuste_stock_operacion_id");
        });

        modelo.Entity<AjusteDetalle>(e =>
        {
            e.ToTable("ajuste_detalle", t =>
            {
                t.HasCheckConstraint("ck_ajuste_detalle_delta", "cantidad_delta <> 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.AjusteId).HasColumnName("ajuste_id");
            e.Property(x => x.ProductoId).HasColumnName("producto_id");
            e.Property(x => x.CantidadDelta).HasColumnName("cantidad_delta").HasPrecision(18, 3);
            e.HasOne(x => x.Producto).WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Ajuste).WithMany(x => x.Lineas).HasForeignKey(x => x.AjusteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<MovimientoStock>(e =>
        {
            e.ToTable("movimiento_stock", t =>
            {
                t.HasCheckConstraint("ck_movimiento_stock_delta", "cantidad_delta <> 0");
                t.HasCheckConstraint("ck_movimiento_stock_origen", "num_nonnulls(recepcion_detalle_id, ajuste_detalle_id, venta_detalle_id) = 1");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ProductoId).HasColumnName("producto_id");
            e.Property(x => x.UbicacionId).HasColumnName("ubicacion_id");
            e.Property(x => x.RecepcionDetalleId).HasColumnName("recepcion_detalle_id");
            e.Property(x => x.AjusteDetalleId).HasColumnName("ajuste_detalle_id");
            e.Property(x => x.CantidadDelta).HasColumnName("cantidad_delta").HasPrecision(18, 3);
            e.Property(x => x.OcurridoEn).HasColumnName("ocurrido_en");
            e.HasOne(x => x.Existencia).WithMany().HasForeignKey(x => new { x.ProductoId, x.UbicacionId }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RecepcionDetalle).WithMany().HasForeignKey(x => x.RecepcionDetalleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AjusteDetalle).WithMany().HasForeignKey(x => x.AjusteDetalleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RecepcionDetalleId).IsUnique();
            e.HasIndex(x => x.AjusteDetalleId).IsUnique();
            e.Property(x => x.VentaDetalleId).HasColumnName("venta_detalle_id");
            e.HasOne(x => x.VentaDetalle).WithMany().HasForeignKey(x => x.VentaDetalleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.VentaDetalleId).IsUnique();
        });

    }
}

using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Modulos.Catalogo;

internal static class MapeoCatalogo
{
    internal const string IndiceCodigoProducto = "uq_codigo_producto_valor";
    internal const string IndiceCodigoUbicacion = "uq_ubicacion_stock_codigo";

    internal static void ConfigurarCatalogo(this ModelBuilder modelo)
    {
        modelo.Entity<Producto>(e =>
        {
            e.ToTable("producto", t =>
            {
                t.HasCheckConstraint("ck_producto_tasa_iva", "tasa_iva IN (0, 5, 10)");
                t.HasCheckConstraint("ck_producto_precio_lista", "precio_lista >= 0");
                t.HasCheckConstraint("ck_producto_unidad_base", "unidad_base IN ('un', 'kg', 'l', 'm')");
            });
            e.HasKey(x => x.Id).HasName("pk_producto");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120);
            e.Property(x => x.CategoriaId).HasColumnName("categoria_id");
            e.Property(x => x.Unidad).HasColumnName("unidad_base").HasMaxLength(8);
            e.Property(x => x.PrecioLista).HasColumnName("precio_lista").HasPrecision(18, 0);
            e.Property(x => x.TasaIva).HasColumnName("tasa_iva");
            e.Property(x => x.Activo).HasColumnName("activo");
            e.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId)
                .HasConstraintName("fk_producto_categoria").OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<CodigoProducto>(e =>
        {
            e.ToTable("codigo_producto");
            e.HasKey(x => x.Id).HasName("pk_codigo_producto");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ProductoId).HasColumnName("producto_id");
            e.Property(x => x.Valor).HasColumnName("valor").HasMaxLength(256);
            e.HasIndex(x => x.Valor).IsUnique().HasDatabaseName(IndiceCodigoProducto);
            e.HasOne<Producto>().WithMany(x => x.Codigos).HasForeignKey(x => x.ProductoId)
                .HasConstraintName("fk_codigo_producto_producto").OnDelete(DeleteBehavior.Cascade);
        });

        modelo.Entity<Categoria>(e =>
        {
            e.ToTable("categoria");
            e.HasKey(x => x.Id).HasName("pk_categoria");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120);
            e.Property(x => x.Activo).HasColumnName("activo");
        });

        modelo.Entity<Cliente>(e =>
        {
            e.ToTable("cliente");
            e.HasKey(x => x.Id).HasName("pk_cliente");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120);
            e.Property(x => x.Documento).HasColumnName("documento").HasMaxLength(40);
            e.Property(x => x.Telefono).HasColumnName("telefono").HasMaxLength(40);
            e.Property(x => x.DireccionReferencia).HasColumnName("direccion_referencia").HasMaxLength(240);
            e.Property(x => x.CorreoElectronico).HasColumnName("correo_electronico").HasMaxLength(254);
            e.Property(x => x.Activo).HasColumnName("activo");
        });

        modelo.Entity<Proveedor>(e =>
        {
            e.ToTable("proveedor");
            e.HasKey(x => x.Id).HasName("pk_proveedor");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120);
            e.Property(x => x.Documento).HasColumnName("documento").HasMaxLength(40);
            e.Property(x => x.Telefono).HasColumnName("telefono").HasMaxLength(40);
            e.Property(x => x.Activo).HasColumnName("activo");
        });

        modelo.Entity<UbicacionStock>(e =>
        {
            e.ToTable("ubicacion_stock");
            e.HasKey(x => x.Id).HasName("pk_ubicacion_stock");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(40);
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120);
            e.Property(x => x.Activo).HasColumnName("activo");
            e.HasIndex(x => x.Codigo).IsUnique().HasDatabaseName(IndiceCodigoUbicacion);
        });
    }
}

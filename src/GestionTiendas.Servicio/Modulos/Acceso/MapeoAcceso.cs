using GestionTiendas.Contratos.Acceso;
using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Modulos.Acceso;

internal static class MapeoAcceso
{
    internal static void ConfigurarAcceso(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Rol>(entidad =>
        {
            entidad.ToTable("rol");
            entidad.HasKey(x => x.Id).HasName("pk_rol");
            entidad.Property(x => x.Id).HasColumnName("id");
            entidad.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(32).IsRequired();
            entidad.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(64).IsRequired();
            entidad.HasIndex(x => x.Codigo).IsUnique().HasDatabaseName("uq_rol_codigo");

            entidad.HasData(
                new Rol { Id = 1, Codigo = RolesAcceso.Gerente, Nombre = "Gerente" },
                new Rol { Id = 2, Codigo = RolesAcceso.Vendedor, Nombre = "Vendedor" });
        });

        modelBuilder.Entity<Empleado>(entidad =>
        {
            entidad.ToTable("empleado");
            entidad.HasKey(x => x.Id).HasName("pk_empleado");
            entidad.Property(x => x.Id).HasColumnName("id");
            entidad.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120).IsRequired();
            entidad.Property(x => x.Telefono).HasColumnName("telefono").HasMaxLength(40);
            entidad.Property(x => x.Activo).HasColumnName("activo").IsRequired();
            entidad.Property(x => x.CreadoEn).HasColumnName("creado_en").IsRequired();
        });

        modelBuilder.Entity<Usuario>(entidad =>
        {
            entidad.ToTable("usuario");
            entidad.HasKey(x => x.Id).HasName("pk_usuario");
            entidad.Property(x => x.Id).HasColumnName("id");
            entidad.Property(x => x.EmpleadoId).HasColumnName("empleado_id").IsRequired();
            entidad.Property(x => x.RolId).HasColumnName("rol_id").IsRequired();
            entidad.Property(x => x.NombreUsuario).HasColumnName("nombre_usuario").HasMaxLength(64).IsRequired();
            entidad.Property(x => x.HashContrasena).HasColumnName("hash_contrasena").HasMaxLength(256).IsRequired();
            entidad.Property(x => x.Activo).HasColumnName("activo").IsRequired();
            entidad.Property(x => x.CreadoEn).HasColumnName("creado_en").IsRequired();

            entidad.HasIndex(x => x.EmpleadoId).IsUnique().HasDatabaseName("uq_usuario_empleado_id");
            entidad.HasIndex(x => x.NombreUsuario).IsUnique().HasDatabaseName("uq_usuario_nombre_usuario");
            entidad.HasIndex(x => x.RolId).HasDatabaseName("ix_usuario_rol_id");

            entidad.HasOne(x => x.Empleado)
                .WithOne(x => x.Usuario)
                .HasForeignKey<Usuario>(x => x.EmpleadoId)
                .HasConstraintName("fk_usuario_empleado")
                .OnDelete(DeleteBehavior.Restrict);

            entidad.HasOne(x => x.Rol)
                .WithMany(x => x.Usuarios)
                .HasForeignKey(x => x.RolId)
                .HasConstraintName("fk_usuario_rol")
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Sesion>(entidad =>
        {
            entidad.ToTable("sesion");
            entidad.HasKey(x => x.Id).HasName("pk_sesion");
            entidad.Property(x => x.Id).HasColumnName("id");
            entidad.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
            entidad.Property(x => x.HashToken).HasColumnName("hash_token").HasMaxLength(64).IsRequired();
            entidad.Property(x => x.CreadaEn).HasColumnName("creada_en").IsRequired();
            entidad.Property(x => x.ExpiraEn).HasColumnName("expira_en").IsRequired();
            entidad.Property(x => x.RevocadaEn).HasColumnName("revocada_en");

            entidad.HasIndex(x => x.HashToken).IsUnique().HasDatabaseName("uq_sesion_hash_token");
            entidad.HasIndex(x => x.UsuarioId).HasDatabaseName("ix_sesion_usuario_id");

            entidad.HasOne(x => x.Usuario)
                .WithMany(x => x.Sesiones)
                .HasForeignKey(x => x.UsuarioId)
                .HasConstraintName("fk_sesion_usuario")
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

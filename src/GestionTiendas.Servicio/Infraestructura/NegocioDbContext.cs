using GestionTiendas.Servicio.Modulos.Acceso;
using GestionTiendas.Servicio.Modulos.Catalogo;
using GestionTiendas.Servicio.Modulos.Stock;
using GestionTiendas.Servicio.Modulos.Ventas;
using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Infraestructura;

public sealed class NegocioDbContext(DbContextOptions<NegocioDbContext> options) : DbContext(options)
{
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Empleado> Empleados => Set<Empleado>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Sesion> Sesiones => Set<Sesion>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<CodigoProducto> CodigosProducto => Set<CodigoProducto>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<UbicacionStock> UbicacionesStock => Set<UbicacionStock>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ConfigurarAcceso();
        modelBuilder.ConfigurarCatalogo();
        modelBuilder.ConfigurarStock();
        modelBuilder.ConfigurarVentas();
    }
}

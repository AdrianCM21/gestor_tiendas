namespace GestionTiendas.Servicio.Modulos.Acceso;

public sealed class Rol
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;

    public ICollection<Usuario> Usuarios { get; set; } = [];
}

public sealed class Empleado
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public bool Activo { get; set; } = true;
    public DateTimeOffset CreadoEn { get; set; }

    public Usuario? Usuario { get; set; }
}

public sealed class Usuario
{
    public int Id { get; set; }
    public int EmpleadoId { get; set; }
    public int RolId { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string HashContrasena { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public DateTimeOffset CreadoEn { get; set; }

    public Empleado Empleado { get; set; } = null!;
    public Rol Rol { get; set; } = null!;
    public ICollection<Sesion> Sesiones { get; set; } = [];
}

public sealed class Sesion
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string HashToken { get; set; } = string.Empty;
    public DateTimeOffset CreadaEn { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }
    public DateTimeOffset? RevocadaEn { get; set; }

    public Usuario Usuario { get; set; } = null!;
}


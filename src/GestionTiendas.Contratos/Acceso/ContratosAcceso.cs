namespace GestionTiendas.Contratos.Acceso;

public static class RutasAcceso
{
    public const string EstadoInicial = "/api/v1/acceso/estado-inicial";
    public const string Inicializar = "/api/v1/acceso/inicializar";
    public const string IniciarSesion = "/api/v1/acceso/iniciar-sesion";
    public const string CerrarSesion = "/api/v1/acceso/cerrar-sesion";
    public const string Yo = "/api/v1/acceso/yo";
    public const string Empleados = "/api/v1/empleados";

    public static string Empleado(int id) => $"{Empleados}/{id}";
    public static string CuentaEmpleado(int id) => $"{Empleados}/{id}/cuenta";
}

public sealed record EstadoInicialAcceso(bool RequiereGerenteInicial);

public sealed record SolicitudInicializarGerente(
    string NombreEmpleado,
    string? Telefono,
    string NombreUsuario,
    string Contrasena);

public sealed record SolicitudInicioSesion(string NombreUsuario, string Contrasena);

public sealed record UsuarioAutenticado(
    int UsuarioId,
    int EmpleadoId,
    string NombreEmpleado,
    string NombreUsuario,
    string RolCodigo,
    string RolNombre,
    IReadOnlyList<string> Permisos);

public sealed record RespuestaInicioSesion(
    string Token,
    DateTimeOffset ExpiraEn,
    UsuarioAutenticado Usuario);

public sealed record CuentaResumen(
    int UsuarioId,
    string NombreUsuario,
    string RolCodigo,
    string RolNombre,
    bool Activo);

public sealed record EmpleadoResumen(
    int Id,
    string Nombre,
    string? Telefono,
    bool Activo,
    CuentaResumen? Cuenta);

public sealed record SolicitudCrearEmpleado(string Nombre, string? Telefono);

public sealed record SolicitudActualizarEmpleado(string Nombre, string? Telefono, bool Activo);

public sealed record SolicitudCrearCuenta(string NombreUsuario, string Contrasena, string RolCodigo);

public sealed record SolicitudActualizarCuenta(string RolCodigo, bool Activo, string? NuevaContrasena);

public sealed record ErrorApi(string Mensaje);


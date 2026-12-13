using System.Security.Claims;
using System.Text.Encodings.Web;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GestionTiendas.Servicio.Modulos.Acceso;

public static class AutenticacionSesion
{
    public const string Esquema = "Bearer";
    public const string ClaimSesionId = "sesion_id";
    public const string ClaimEmpleadoId = "empleado_id";
    public const string ClaimPermiso = "permiso";
}

public sealed class AutenticacionSesionHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IServiceProvider serviceProvider,
    TimeProvider reloj)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var encabezado))
        {
            return AuthenticateResult.NoResult();
        }

        var texto = encabezado.ToString().Trim();
        if (!texto.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.Fail("Encabezado de autorización inválido.");
        }

        var token = texto["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            return AuthenticateResult.Fail("Falta el token de sesión.");
        }

        var db = serviceProvider.GetService<NegocioDbContext>();
        if (db is null)
        {
            return AuthenticateResult.Fail("La base de datos no está configurada.");
        }

        var hash = ServicioAcceso.CalcularHashToken(token);
        var ahora = reloj.GetUtcNow();

        var sesion = await db.Sesiones
            .AsNoTracking()
            .Include(s => s.Usuario)
                .ThenInclude(u => u.Rol)
            .Include(s => s.Usuario)
                .ThenInclude(u => u.Empleado)
            .FirstOrDefaultAsync(s => s.HashToken == hash, Context.RequestAborted);

        if (sesion is null
            || sesion.RevocadaEn is not null
            || sesion.ExpiraEn <= ahora
            || !sesion.Usuario.Activo
            || !sesion.Usuario.Empleado.Activo)
        {
            return AuthenticateResult.Fail("La sesión no es válida o fue cerrada.");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, sesion.Usuario.Id.ToString()),
            new(ClaimTypes.Name, sesion.Usuario.NombreUsuario),
            new(ClaimTypes.Role, sesion.Usuario.Rol.Codigo),
            new(AutenticacionSesion.ClaimSesionId, sesion.Id.ToString()),
            new(AutenticacionSesion.ClaimEmpleadoId, sesion.Usuario.EmpleadoId.ToString())
        };

        foreach (var permiso in Permisos.ObtenerPorRol(sesion.Usuario.Rol.Codigo))
        {
            claims.Add(new Claim(AutenticacionSesion.ClaimPermiso, permiso));
        }

        var identidad = new ClaimsIdentity(claims, AutenticacionSesion.Esquema);
        var principal = new ClaimsPrincipal(identidad);
        var ticket = new AuthenticationTicket(principal, AutenticacionSesion.Esquema);
        return AuthenticateResult.Success(ticket);
    }
}


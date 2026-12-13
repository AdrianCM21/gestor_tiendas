using System.Security.Cryptography;
using System.Text;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Servicio.Helpers;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Modulos.Acceso;

public sealed class ServicioAcceso(
    NegocioDbContext db,
    IPasswordHasher<Usuario> hasher,
    TimeProvider reloj)
{
    public static readonly TimeSpan DuracionSesion = TimeSpan.FromHours(12);
    private const int LongitudMinimaContrasena = 8;

    public static string CalcularHashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexStringLower(bytes);
    }

    public async Task<EstadoInicialAcceso> ObtenerEstadoInicialAsync(CancellationToken ct)
    {
        var hayUsuarios = await db.Usuarios.AnyAsync(ct);
        return new EstadoInicialAcceso(!hayUsuarios);
    }

    public async Task<ResultadoOperacion<UsuarioAutenticado>> InicializarGerenteAsync(
        SolicitudInicializarGerente solicitud,
        CancellationToken ct)
    {
        var nombre = solicitud.NombreEmpleado?.Trim() ?? string.Empty;
        var nombreUsuario = NormalizarUsuario(solicitud.NombreUsuario);
        var telefono = NormalizarTelefono(solicitud.Telefono);

        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 120)
        {
            return ResultadoOperacion<UsuarioAutenticado>.Fallo(400, "Ingresá el nombre del gerente (hasta 120 caracteres).");
        }

        if (string.IsNullOrWhiteSpace(nombreUsuario) || nombreUsuario.Length > 64)
        {
            return ResultadoOperacion<UsuarioAutenticado>.Fallo(400, "Ingresá un nombre de usuario válido (hasta 64 caracteres).");
        }

        if (string.IsNullOrEmpty(solicitud.Contrasena) || solicitud.Contrasena.Length < LongitudMinimaContrasena)
        {
            return ResultadoOperacion<UsuarioAutenticado>.Fallo(400, $"La contraseña debe tener al menos {LongitudMinimaContrasena} caracteres.");
        }

        if (await db.Usuarios.AnyAsync(ct))
        {
            return ResultadoOperacion<UsuarioAutenticado>.Fallo(409, "El sistema ya tiene un gerente configurado.");
        }

        var rolGerente = await db.Roles.FirstAsync(r => r.Codigo == RolesAcceso.Gerente, ct);
        var ahora = reloj.GetUtcNow();

        var empleado = new Empleado
        {
            Nombre = nombre,
            Telefono = telefono,
            Activo = true,
            CreadoEn = ahora
        };

        var usuario = new Usuario
        {
            Empleado = empleado,
            RolId = rolGerente.Id,
            Rol = rolGerente,
            NombreUsuario = nombreUsuario,
            Activo = true,
            CreadoEn = ahora
        };
        usuario.HashContrasena = hasher.HashPassword(usuario, solicitud.Contrasena);

        db.Empleados.Add(empleado);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(ct);

        return ResultadoOperacion<UsuarioAutenticado>.Creado(MapearUsuarioAutenticado(usuario));
    }

    public async Task<ResultadoOperacion<RespuestaInicioSesion>> IniciarSesionAsync(
        SolicitudInicioSesion solicitud,
        CancellationToken ct)
    {
        var usuario = await VerificarCredencialesAsync(solicitud.NombreUsuario, solicitud.Contrasena, ct);
        if (usuario is null)
            return ResultadoOperacion<RespuestaInicioSesion>.Fallo(401, "Usuario o contraseña incorrectos.");

        var ahora = reloj.GetUtcNow();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var sesion = new Sesion
        {
            UsuarioId = usuario.Id,
            HashToken = CalcularHashToken(token),
            CreadaEn = ahora,
            ExpiraEn = ahora.Add(DuracionSesion)
        };

        db.Sesiones.Add(sesion);
        await db.SaveChangesAsync(ct);

        return ResultadoOperacion<RespuestaInicioSesion>.Ok(
            new RespuestaInicioSesion(token, sesion.ExpiraEn, MapearUsuarioAutenticado(usuario)));
    }

    internal async Task<Usuario?> VerificarCredencialesAsync(string nombre, string contrasena, CancellationToken ct)
    {
        var nombreUsuario = NormalizarUsuario(nombre);
        if (string.IsNullOrWhiteSpace(nombreUsuario) || nombreUsuario.Length > 64 || string.IsNullOrEmpty(contrasena))
            return null;

        var usuario = await db.Usuarios.Include(u => u.Empleado).Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario, ct);
        if (usuario is null || !usuario.Activo || !usuario.Empleado.Activo)
            return null;

        var verificacion = hasher.VerifyHashedPassword(usuario, usuario.HashContrasena, contrasena);
        if (verificacion == PasswordVerificationResult.Failed)
            return null;
        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.HashContrasena = hasher.HashPassword(usuario, contrasena);
        return usuario;
    }

    public async Task CerrarSesionAsync(int sesionId, CancellationToken ct)
    {
        var sesion = await db.Sesiones.FirstOrDefaultAsync(s => s.Id == sesionId, ct);
        if (sesion is not null && sesion.RevocadaEn is null)
        {
            sesion.RevocadaEn = reloj.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<UsuarioAutenticado?> ObtenerPerfilAsync(int usuarioId, CancellationToken ct)
    {
        var usuario = await db.Usuarios
            .AsNoTracking()
            .Include(u => u.Empleado)
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.Id == usuarioId, ct);

        return usuario is null ? null : MapearUsuarioAutenticado(usuario);
    }

    public async Task<IReadOnlyList<EmpleadoResumen>> ListarEmpleadosAsync(CancellationToken ct)
    {
        var empleados = await db.Empleados
            .AsNoTracking()
            .Include(e => e.Usuario)
                .ThenInclude(u => u!.Rol)
            .OrderBy(e => e.Nombre)
            .ToListAsync(ct);

        return empleados.Select(MapearEmpleado).ToList();
    }

    public async Task<ResultadoOperacion<EmpleadoResumen>> CrearEmpleadoAsync(
        SolicitudCrearEmpleado solicitud,
        CancellationToken ct)
    {
        var nombre = solicitud.Nombre?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 120)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "Ingresá el nombre del empleado (hasta 120 caracteres).");
        }

        var telefono = NormalizarTelefono(solicitud.Telefono);
        if (telefono is not null && telefono.Length > 40)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "El teléfono puede tener hasta 40 caracteres.");
        }

        var empleado = new Empleado
        {
            Nombre = nombre,
            Telefono = telefono,
            Activo = true,
            CreadoEn = reloj.GetUtcNow()
        };

        db.Empleados.Add(empleado);
        await db.SaveChangesAsync(ct);

        return ResultadoOperacion<EmpleadoResumen>.Creado(MapearEmpleado(empleado));
    }

    public async Task<ResultadoOperacion<EmpleadoResumen>> ActualizarEmpleadoAsync(
        int empleadoId,
        SolicitudActualizarEmpleado solicitud,
        CancellationToken ct)
    {
        var nombre = solicitud.Nombre?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 120)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "Ingresá el nombre del empleado (hasta 120 caracteres).");
        }

        var telefono = NormalizarTelefono(solicitud.Telefono);
        if (telefono is not null && telefono.Length > 40)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "El teléfono puede tener hasta 40 caracteres.");
        }

        var empleado = await db.Empleados
            .Include(e => e.Usuario)
                .ThenInclude(u => u!.Rol)
            .FirstOrDefaultAsync(e => e.Id == empleadoId, ct);

        if (empleado is null)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(404, "No se encontró el empleado.");
        }

        if (!solicitud.Activo
            && empleado.Activo
            && empleado.Usuario is { Activo: true, Rol.Codigo: RolesAcceso.Gerente }
            && await ContarGerentesActivosAsync(ct) <= 1)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(409, "No se puede desactivar al único gerente activo.");
        }

        var seDesactivo = empleado.Activo && !solicitud.Activo;
        empleado.Nombre = nombre;
        empleado.Telefono = telefono;
        empleado.Activo = solicitud.Activo;

        if (seDesactivo && empleado.Usuario is not null)
        {
            await RevocarSesionesDeUsuarioAsync(empleado.Usuario.Id, ct);
        }

        await db.SaveChangesAsync(ct);
        return ResultadoOperacion<EmpleadoResumen>.Ok(MapearEmpleado(empleado));
    }

    public async Task<ResultadoOperacion<EmpleadoResumen>> CrearCuentaAsync(
        int empleadoId,
        SolicitudCrearCuenta solicitud,
        CancellationToken ct)
    {
        var nombreUsuario = NormalizarUsuario(solicitud.NombreUsuario);
        if (string.IsNullOrWhiteSpace(nombreUsuario) || nombreUsuario.Length > 64)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "Ingresá un nombre de usuario válido (hasta 64 caracteres).");
        }

        if (string.IsNullOrEmpty(solicitud.Contrasena) || solicitud.Contrasena.Length < LongitudMinimaContrasena)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, $"La contraseña debe tener al menos {LongitudMinimaContrasena} caracteres.");
        }

        var codigoRol = solicitud.RolCodigo?.Trim().ToLowerInvariant() ?? string.Empty;
        var rol = await db.Roles.FirstOrDefaultAsync(r => r.Codigo == codigoRol, ct);
        if (rol is null)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "Elegí un rol válido (gerente o vendedor).");
        }

        var empleado = await db.Empleados
            .Include(e => e.Usuario)
            .FirstOrDefaultAsync(e => e.Id == empleadoId, ct);

        if (empleado is null)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(404, "No se encontró el empleado.");
        }

        if (empleado.Usuario is not null)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(409, "Este empleado ya tiene una cuenta asignada.");
        }

        if (await db.Usuarios.AnyAsync(u => u.NombreUsuario == nombreUsuario, ct))
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(409, "Ese nombre de usuario ya está en uso.");
        }

        var usuario = new Usuario
        {
            EmpleadoId = empleado.Id,
            Empleado = empleado,
            RolId = rol.Id,
            Rol = rol,
            NombreUsuario = nombreUsuario,
            Activo = true,
            CreadoEn = reloj.GetUtcNow()
        };
        usuario.HashContrasena = hasher.HashPassword(usuario, solicitud.Contrasena);

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(ct);

        empleado.Usuario = usuario;
        return ResultadoOperacion<EmpleadoResumen>.Creado(MapearEmpleado(empleado));
    }

    public async Task<ResultadoOperacion<EmpleadoResumen>> ActualizarCuentaAsync(
        int empleadoId,
        SolicitudActualizarCuenta solicitud,
        CancellationToken ct)
    {
        var codigoRol = solicitud.RolCodigo?.Trim().ToLowerInvariant() ?? string.Empty;
        var rol = await db.Roles.FirstOrDefaultAsync(r => r.Codigo == codigoRol, ct);
        if (rol is null)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, "Elegí un rol válido (gerente o vendedor).");
        }

        if (!string.IsNullOrEmpty(solicitud.NuevaContrasena)
            && solicitud.NuevaContrasena.Length < LongitudMinimaContrasena)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(400, $"La contraseña debe tener al menos {LongitudMinimaContrasena} caracteres.");
        }

        var empleado = await db.Empleados
            .Include(e => e.Usuario)
                .ThenInclude(u => u!.Rol)
            .FirstOrDefaultAsync(e => e.Id == empleadoId, ct);

        if (empleado?.Usuario is null)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(404, "No se encontró la cuenta del empleado.");
        }

        var usuario = empleado.Usuario;
        var eraGerenteActivo = empleado.Activo && usuario.Activo && usuario.Rol.Codigo == RolesAcceso.Gerente;
        var sigueSiendoGerenteActivo = empleado.Activo && solicitud.Activo && rol.Codigo == RolesAcceso.Gerente;

        if (eraGerenteActivo && !sigueSiendoGerenteActivo && await ContarGerentesActivosAsync(ct) <= 1)
        {
            return ResultadoOperacion<EmpleadoResumen>.Fallo(409, "No se puede quitar el acceso al único gerente activo.");
        }

        var debeRevocar = (usuario.Activo && !solicitud.Activo)
            || usuario.RolId != rol.Id
            || !string.IsNullOrEmpty(solicitud.NuevaContrasena);

        usuario.RolId = rol.Id;
        usuario.Rol = rol;
        usuario.Activo = solicitud.Activo;

        if (!string.IsNullOrEmpty(solicitud.NuevaContrasena))
        {
            usuario.HashContrasena = hasher.HashPassword(usuario, solicitud.NuevaContrasena);
        }

        if (debeRevocar)
        {
            await RevocarSesionesDeUsuarioAsync(usuario.Id, ct);
        }

        await db.SaveChangesAsync(ct);
        return ResultadoOperacion<EmpleadoResumen>.Ok(MapearEmpleado(empleado));
    }

    private Task<int> ContarGerentesActivosAsync(CancellationToken ct) =>
        db.Usuarios.CountAsync(
            u => u.Activo && u.Empleado.Activo && u.Rol.Codigo == RolesAcceso.Gerente,
            ct);

    private async Task RevocarSesionesDeUsuarioAsync(int usuarioId, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var sesionesActivas = await db.Sesiones
            .Where(s => s.UsuarioId == usuarioId && s.RevocadaEn == null)
            .ToListAsync(ct);

        foreach (var sesion in sesionesActivas)
        {
            sesion.RevocadaEn = ahora;
        }
    }

    private static string NormalizarUsuario(string? nombreUsuario) =>
        nombreUsuario?.Trim().ToLowerInvariant() ?? string.Empty;

    private static string? NormalizarTelefono(string? telefono)
    {
        var limpio = telefono?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }

    private static UsuarioAutenticado MapearUsuarioAutenticado(Usuario usuario) =>
        new(
            usuario.Id,
            usuario.EmpleadoId,
            usuario.Empleado.Nombre,
            usuario.NombreUsuario,
            usuario.Rol.Codigo,
            usuario.Rol.Nombre,
            Permisos.ObtenerPorRol(usuario.Rol.Codigo));

    private static EmpleadoResumen MapearEmpleado(Empleado empleado) =>
        new(
            empleado.Id,
            empleado.Nombre,
            empleado.Telefono,
            empleado.Activo,
            empleado.Usuario is null
                ? null
                : new CuentaResumen(
                    empleado.Usuario.Id,
                    empleado.Usuario.NombreUsuario,
                    empleado.Usuario.Rol.Codigo,
                    empleado.Usuario.Rol.Nombre,
                    empleado.Usuario.Activo));
}


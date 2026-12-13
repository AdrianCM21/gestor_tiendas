using Microsoft.AspNetCore.DataProtection;
using GestionTiendas.Contratos;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Servicio.Modulos.Acceso;
using GestionTiendas.Servicio.Modulos.Catalogo;
using GestionTiendas.Servicio.Modulos.Stock;
using GestionTiendas.Servicio.Modulos.Ventas;
using GestionTiendas.Servicio.Infraestructura;
using GestionTiendas.Servicio.Instalacion;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.ServiceProcess;

if (args is ["--preparar-postgresql", var carpetaBinarios, var carpetaDatos])
{
    if (!OperatingSystem.IsWindows())
    {
        Console.Error.WriteLine("La preparación del paquete PostgreSQL win-x64 se ejecuta en Windows o Wine.");
        Environment.ExitCode = 1;
        return;
    }

    try
    {
        await PreparacionPostgres.Ejecutar(carpetaBinarios, carpetaDatos);
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"No se pudo preparar PostgreSQL. {error.GetType().Name} (0x{error.HResult:X8}).");
        Console.Error.WriteLine(error.StackTrace);
        Environment.ExitCode = 1;
    }
    return;
}

if (args is ["--esperar-servicio", var nombreServicio, var estadoServicio])
{
    if (!OperatingSystem.IsWindows() ||
        !Enum.TryParse<ServiceControllerStatus>(estadoServicio, out var estado))
    {
        Environment.ExitCode = 1;
        return;
    }
    try
    {
        using var servicio = new ServiceController(nombreServicio);
        servicio.WaitForStatus(estado, TimeSpan.FromSeconds(30));
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"No se pudo esperar el servicio {nombreServicio}. {error.Message}");
        Environment.ExitCode = 1;
    }
    return;
}

var soloMigrar = args.Contains("--migrar", StringComparer.OrdinalIgnoreCase);

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService(options => options.ServiceName = "GestionTiendas");
builder.Configuration.AddJsonFile(
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "GestionTiendas", "servicio.json"),
    optional: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(args);

builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? EstadoServicio.DireccionLocal);

var connectionString = builder.Configuration.GetConnectionString("GestionTiendas");
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContext<NegocioDbContext>(options => options.UseNpgsql(connectionString));
    builder.Services.AddScoped<ServicioAcceso>();
    builder.Services.AddScoped<ServicioCatalogo>();
    builder.Services.AddScoped<ServicioStock>();
    builder.Services.AddScoped<ServicioCarrito>();
    builder.Services.AddScoped<ServicioCobro>();
    builder.Services.AddDataProtection();
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

builder.Services.AddAuthentication(AutenticacionSesion.Esquema)
    .AddScheme<AuthenticationSchemeOptions, AutenticacionSesionHandler>(AutenticacionSesion.Esquema, _ => { });

builder.Services.AddAuthorization(opciones =>
{
    foreach (var permiso in Permisos.Todos)
    {
        opciones.AddPolicy(permiso, politica =>
            politica.RequireAuthenticatedUser()
                .RequireClaim(AutenticacionSesion.ClaimPermiso, permiso));
    }
});

var app = builder.Build();

if (soloMigrar)
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        Console.Error.WriteLine("Configurá ConnectionStrings__GestionTiendas antes de ejecutar --migrar.");
        Environment.ExitCode = 1;
        return;
    }

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<NegocioDbContext>();
    await db.Database.MigrateAsync();
    Console.WriteLine("Migraciones aplicadas correctamente.");
    return;
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet(EstadoServicio.Ruta, async (HttpContext context, CancellationToken cancellationToken) =>
{
    var db = context.RequestServices.GetService<NegocioDbContext>();
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeout.CancelAfter(TimeSpan.FromSeconds(3));
    var disponible = db is not null && await db.Database.CanConnectAsync(timeout.Token);
    var estado = new EstadoServicio(EstadoServicio.VersionActual, disponible);
    return Results.Json(estado, statusCode: disponible ? 200 : 503);
}).AllowAnonymous();

if (!string.IsNullOrWhiteSpace(connectionString))
{
    app.MapEndpointsAcceso();
    app.MapEndpointsCatalogo();
    app.MapEndpointsStock();
    app.MapEndpointsVentas();
}

app.Run();

public partial class Program;

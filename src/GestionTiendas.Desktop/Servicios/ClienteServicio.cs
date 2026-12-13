using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GestionTiendas.Contratos;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Ventas;

namespace GestionTiendas.Desktop.Servicios;

public readonly record struct ResultadoApi<T>(bool Ok, T? Datos, string? Error, HttpStatusCode? CodigoHttp = null);

public sealed class ClienteServicio
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public Uri? DireccionBase { get; private set; }
    public string? Token { get; private set; }
    public UsuarioAutenticado? UsuarioActual { get; private set; }

    public void EstablecerDireccion(Uri direccion) => DireccionBase = direccion;

    public bool TienePermiso(string permiso) =>
        UsuarioActual?.Permisos.Contains(permiso, StringComparer.Ordinal) == true;

    public async Task<ResultadoApi<EstadoServicio>> ProbarEstadoAsync(Uri direccion)
    {
        try
        {
            using var respuesta = await http.GetAsync(new Uri(direccion, EstadoServicio.Ruta));
            if (respuesta.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable))
            {
                return new(false, null, "La dirección no responde como servicio de Gestión de tiendas.", respuesta.StatusCode);
            }

            var estado = await respuesta.Content.ReadFromJsonAsync<EstadoServicio>();
            if (estado?.Version != EstadoServicio.VersionActual)
            {
                return new(false, estado, "La terminal y el servicio necesitan versiones compatibles.", respuesta.StatusCode);
            }

            DireccionBase = direccion;
            return new(true, estado, null, respuesta.StatusCode);
        }
        catch (HttpRequestException)
        {
            return new(false, null, "No se pudo conectar. Revisá la dirección y que la PC principal esté encendida.");
        }
        catch (TaskCanceledException)
        {
            return new(false, null, "La conexión tardó demasiado. Revisá la red local e intentá de nuevo.");
        }
        catch (JsonException)
        {
            return new(false, null, "La dirección respondió con un formato desconocido.");
        }
    }

    public Task<ResultadoApi<EstadoInicialAcceso>> ObtenerEstadoInicialAsync() =>
        EnviarAsync<EstadoInicialAcceso>(HttpMethod.Get, RutasAcceso.EstadoInicial);

    public Task<ResultadoApi<UsuarioAutenticado>> InicializarGerenteAsync(SolicitudInicializarGerente solicitud) =>
        EnviarAsync<UsuarioAutenticado>(HttpMethod.Post, RutasAcceso.Inicializar, solicitud);

    public async Task<ResultadoApi<RespuestaInicioSesion>> IniciarSesionAsync(SolicitudInicioSesion solicitud)
    {
        var resultado = await EnviarAsync<RespuestaInicioSesion>(HttpMethod.Post, RutasAcceso.IniciarSesion, solicitud);
        if (resultado.Ok && resultado.Datos is not null)
        {
            Token = resultado.Datos.Token;
            UsuarioActual = resultado.Datos.Usuario;
        }

        return resultado;
    }

    public async Task CerrarSesionAsync()
    {
        if (DireccionBase is not null && !string.IsNullOrWhiteSpace(Token))
        {
            try
            {
                using var req = CrearRequest(HttpMethod.Post, RutasAcceso.CerrarSesion);
                using var _ = await http.SendAsync(req);
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }
        }

        Token = null;
        UsuarioActual = null;
    }

    public Task<ResultadoApi<List<EmpleadoResumen>>> ListarEmpleadosAsync() =>
        EnviarAsync<List<EmpleadoResumen>>(HttpMethod.Get, RutasAcceso.Empleados);

    public Task<ResultadoApi<EmpleadoResumen>> CrearEmpleadoAsync(SolicitudCrearEmpleado solicitud) =>
        EnviarAsync<EmpleadoResumen>(HttpMethod.Post, RutasAcceso.Empleados, solicitud);

    public Task<ResultadoApi<EmpleadoResumen>> ActualizarEmpleadoAsync(int id, SolicitudActualizarEmpleado solicitud) =>
        EnviarAsync<EmpleadoResumen>(HttpMethod.Put, RutasAcceso.Empleado(id), solicitud);

    public Task<ResultadoApi<EmpleadoResumen>> CrearCuentaAsync(int empleadoId, SolicitudCrearCuenta solicitud) =>
        EnviarAsync<EmpleadoResumen>(HttpMethod.Post, RutasAcceso.CuentaEmpleado(empleadoId), solicitud);

    public Task<ResultadoApi<EmpleadoResumen>> ActualizarCuentaAsync(int empleadoId, SolicitudActualizarCuenta solicitud) =>
        EnviarAsync<EmpleadoResumen>(HttpMethod.Put, RutasAcceso.CuentaEmpleado(empleadoId), solicitud);

    public Task<ResultadoApi<List<T>>> ListarFichasAsync<T>(string ruta, string? busqueda = null) =>
        EnviarAsync<List<T>>(HttpMethod.Get, string.IsNullOrWhiteSpace(busqueda)
            ? ruta
            : $"{ruta}?busqueda={Uri.EscapeDataString(busqueda.Trim())}");

    public Task<ResultadoApi<T>> GuardarFichaAsync<T>(string ruta, long? id, object solicitud) =>
        id is null
            ? EnviarAsync<T>(HttpMethod.Post, ruta, solicitud)
            : EnviarAsync<T>(HttpMethod.Put, $"{ruta}/{id}", solicitud);

    public Task<ResultadoApi<TerminalVentas>> ObtenerTerminalVentasAsync(Guid id) =>
        EnviarAsync<TerminalVentas>(HttpMethod.Get, $"{RutasVentas.Terminales}/{id}");

    public Task<ResultadoApi<TerminalVentas>> AsignarTerminalVentasAsync(Guid id, long ubicacionId) =>
        EnviarAsync<TerminalVentas>(HttpMethod.Put, $"{RutasVentas.Terminales}/{id}", new AsignarTerminal(ubicacionId));

    private async Task<ResultadoApi<T>> EnviarAsync<T>(HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        if (DireccionBase is null)
        {
            return new(false, default, "Primero conectate al servicio del negocio.");
        }

        try
        {
            using var req = CrearRequest(metodo, ruta, cuerpo);
            using var resp = await http.SendAsync(req);

            if (resp.IsSuccessStatusCode)
            {
                var datos = await resp.Content.ReadFromJsonAsync<T>();
                return new(true, datos, null, resp.StatusCode);
            }

            var mensaje = await LeerMensajeErrorAsync(resp);
            return new(false, default, mensaje, resp.StatusCode);
        }
        catch (HttpRequestException)
        {
            return new(false, default, "No se pudo comunicar con el servicio. Revisá la conexión.");
        }
        catch (TaskCanceledException)
        {
            return new(false, default, "El servicio tardó demasiado en responder.");
        }
        catch (JsonException)
        {
            return new(false, default, "El servicio devolvió una respuesta inesperada.");
        }
    }

    private HttpRequestMessage CrearRequest(HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        var req = new HttpRequestMessage(metodo, new Uri(DireccionBase!, ruta));
        if (!string.IsNullOrWhiteSpace(Token))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        }

        if (cuerpo is not null)
        {
            req.Content = JsonContent.Create(cuerpo);
        }

        return req;
    }

    private static async Task<string> LeerMensajeErrorAsync(HttpResponseMessage resp)
    {
        try
        {
            var error = await resp.Content.ReadFromJsonAsync<ErrorApi>();
            if (!string.IsNullOrWhiteSpace(error?.Mensaje))
            {
                return error.Mensaje;
            }
        }
        catch (JsonException)
        {
        }

        return resp.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "La sesión expiró o las credenciales no son válidas.",
            HttpStatusCode.Forbidden => "Tu rol no tiene permiso para realizar esta acción.",
            _ => $"No se pudo completar la operación ({(int)resp.StatusCode})."
        };
    }
}


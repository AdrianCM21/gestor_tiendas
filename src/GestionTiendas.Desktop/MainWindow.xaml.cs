using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using GestionTiendas.Contratos;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Desktop.Modulos.Catalogo;
using GestionTiendas.Desktop.Modulos.Stock;
using GestionTiendas.Desktop.Modulos.Ventas;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop;

public partial class MainWindow : Window
{
    private readonly ClienteServicio cliente = new();
    private VistaStock? vistaStock;
    private VistaVentas? vistaVentas;
    private static readonly string ArchivoDireccion = Path.Combine(
        Environment.GetEnvironmentVariable("GESTION_TIENDAS_PREFERENCIAS_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GestionTiendas"),
        "direccion.txt");

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            Direccion.Text = File.Exists(ArchivoDireccion)
                ? File.ReadAllText(ArchivoDireccion).Trim()
                : EstadoServicio.DireccionLocal;
        }
        catch (IOException)
        {
            Direccion.Text = EstadoServicio.DireccionLocal;
        }
        catch (UnauthorizedAccessException)
        {
            Direccion.Text = EstadoServicio.DireccionLocal;
        }
    }

    private async void Probar_Click(object sender, RoutedEventArgs e)
    {
        ContinuarAcceso.Visibility = Visibility.Collapsed;

        if (!Uri.TryCreate(Direccion.Text.Trim(), UriKind.Absolute, out var direccion)
            || direccion.Scheme is not ("http" or "https")
            || direccion.UserInfo.Length != 0)
        {
            Estado.Text = "Ingresá una dirección como http://PC-CAJA:5184.";
            return;
        }

        Probar.IsEnabled = false;
        Estado.Text = "Comprobando la conexión…";
        try
        {
            var resultado = await cliente.ProbarEstadoAsync(direccion);
            if (!resultado.Ok || resultado.Datos is null)
            {
                Estado.Text = resultado.Error ?? "No se pudo comprobar el servicio.";
                return;
            }

            var disponible = resultado.CodigoHttp == HttpStatusCode.OK && resultado.Datos.BaseDisponible;
            Estado.Text = disponible
                ? "Conectado. La base del negocio está disponible."
                : "El servicio respondió. La base del negocio todavía no está disponible.";

            if (disponible)
            {
                ContinuarAcceso.Visibility = Visibility.Visible;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ArchivoDireccion)!);
                await File.WriteAllTextAsync(ArchivoDireccion, direccion.AbsoluteUri);
            }
            catch (IOException)
            {
                Estado.Text += " No se pudo guardar la dirección.";
            }
            catch (UnauthorizedAccessException)
            {
                Estado.Text += " No se pudo guardar la dirección.";
            }
        }
        finally
        {
            Probar.IsEnabled = true;
        }
    }

    private async void ContinuarAcceso_Click(object sender, RoutedEventArgs e)
    {
        ContinuarAcceso.IsEnabled = false;
        try
        {
            var estadoInicial = await cliente.ObtenerEstadoInicialAsync();
            if (!estadoInicial.Ok || estadoInicial.Datos is null)
            {
                Estado.Text = estadoInicial.Error ?? "No se pudo consultar el estado de acceso.";
                return;
            }

            if (estadoInicial.Datos.RequiereGerenteInicial)
            {
                MostrarPanel(PanelInicializar);
                InitNombre.Focus();
            }
            else
            {
                MostrarPanel(PanelLogin);
                LoginUsuario.Focus();
            }
        }
        finally
        {
            ContinuarAcceso.IsEnabled = true;
        }
    }

    private async void InicializarGerente_Click(object sender, RoutedEventArgs e)
    {
        BtnInicializar.IsEnabled = false;
        EstadoInicializar.Text = "Creando cuenta de gerente…";
        try
        {
            var solicitud = new SolicitudInicializarGerente(
                InitNombre.Text,
                InitTelefono.Text,
                InitUsuario.Text,
                InitContrasena.Password);

            var resultado = await cliente.InicializarGerenteAsync(solicitud);
            if (!resultado.Ok || resultado.Datos is null)
            {
                EstadoInicializar.Text = resultado.Error ?? "No se pudo crear el gerente inicial.";
                return;
            }

            LoginUsuario.Text = resultado.Datos.NombreUsuario;
            LoginContrasena.Password = string.Empty;
            InitContrasena.Password = string.Empty;
            EstadoLogin.Text = "Gerente creado. Iniciá sesión para ingresar.";
            MostrarPanel(PanelLogin);
            LoginContrasena.Focus();
        }
        finally
        {
            BtnInicializar.IsEnabled = true;
        }
    }

    private async void Ingresar_Click(object sender, RoutedEventArgs e)
    {
        BtnIngresar.IsEnabled = false;
        EstadoLogin.Text = "Verificando credenciales…";
        try
        {
            var resultado = await cliente.IniciarSesionAsync(
                new SolicitudInicioSesion(LoginUsuario.Text, LoginContrasena.Password));

            if (!resultado.Ok || resultado.Datos is null)
            {
                EstadoLogin.Text = resultado.Error ?? "No se pudo iniciar sesión.";
                return;
            }

            LoginContrasena.Password = string.Empty;
            EstadoLogin.Text = string.Empty;
            AbrirEspacioDeTrabajo(resultado.Datos.Usuario);
        }
        finally
        {
            BtnIngresar.IsEnabled = true;
        }
    }

    private async void CerrarSesion_Click(object sender, RoutedEventArgs e)
    {
        await cliente.CerrarSesionAsync();
        LoginContrasena.Password = string.Empty;
        EstadoLogin.Text = "Sesión cerrada.";
        Width = 560;
        Height = 420;
        MostrarPanel(PanelLogin);
        LoginUsuario.Focus();
    }

    private void VolverAConexion_Click(object sender, RoutedEventArgs e)
    {
        MostrarPanel(PanelConexion);
    }

    private void AbrirEspacioDeTrabajo(UsuarioAutenticado usuario)
    {
        EtiquetaUsuarioActual.Text = $"{usuario.NombreEmpleado} · {usuario.RolNombre}";
        NavVentas.Visibility = cliente.TienePermiso(Permisos.VentasCrear) ? Visibility.Visible : Visibility.Collapsed;
        NavCobranza.Visibility = cliente.TienePermiso(Permisos.CreditosCobrar) ? Visibility.Visible : Visibility.Collapsed;
        NavStock.Visibility = cliente.TienePermiso(Permisos.StockConsultar) || cliente.TienePermiso(Permisos.ClientesConsultar)
            ? Visibility.Visible : Visibility.Collapsed;
        NavInventario.Visibility = cliente.TienePermiso(Permisos.StockConsultar) ? Visibility.Visible : Visibility.Collapsed;
        NavEmpleados.Visibility = cliente.TienePermiso(Permisos.EmpleadosGestionar) ? Visibility.Visible : Visibility.Collapsed;

        TituloBienvenida.Text = $"Hola, {usuario.NombreEmpleado}";
        DetallePermisos.Text = cliente.TienePermiso(Permisos.EmpleadosGestionar)
            ? $"Rol: {usuario.RolNombre}. Tenés acceso completo, incluido el módulo de Empleados y acceso."
            : $"Rol: {usuario.RolNombre}. Podés vender, cobrar créditos, consultar stock, gestionar clientes y operar tu caja.";

        VistaResumen.Visibility = Visibility.Visible;
        VistaEmpleados.Visibility = Visibility.Collapsed;
        CerrarCatalogo();

        Width = 980;
        Height = 640;
        MostrarPanel(PanelTrabajo);
    }

    private void NavResumen_Click(object sender, RoutedEventArgs e)
    {
        VistaResumen.Visibility = Visibility.Visible;
        VistaEmpleados.Visibility = Visibility.Collapsed;
        CerrarCatalogo();
    }

    private void NavProximoModulo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button boton && boton.Tag is string nombreModulo)
        {
            TituloBienvenida.Text = nombreModulo;
            DetallePermisos.Text = "Tu rol tiene permiso para operar este módulo. Se implementará en su fase correspondiente.";
            VistaResumen.Visibility = Visibility.Visible;
            VistaEmpleados.Visibility = Visibility.Collapsed;
            CerrarCatalogo();
        }
    }

    private async void NavEmpleados_Click(object sender, RoutedEventArgs e)
    {
        if (!cliente.TienePermiso(Permisos.EmpleadosGestionar))
        {
            return;
        }

        VistaResumen.Visibility = Visibility.Collapsed;
        VistaEmpleados.Visibility = Visibility.Visible;
        CerrarCatalogo();
        await VistaEmpleados.CargarAsync(cliente);
    }

    private async void NavCatalogo_Click(object sender, RoutedEventArgs e)
    {
        if (!cliente.TienePermiso(Permisos.StockConsultar) && !cliente.TienePermiso(Permisos.ClientesConsultar))
            return;
        if (ContenidoCatalogo.Content is VistaCatalogo)
            return;

        VistaResumen.Visibility = Visibility.Collapsed;
        VistaEmpleados.Visibility = Visibility.Collapsed;
        var vista = new VistaCatalogo();
        ContenidoCatalogo.Content = vista;
        ContenidoCatalogo.Visibility = Visibility.Visible;
        await vista.CargarAsync(cliente);
    }

    private async void NavInventario_Click(object sender, RoutedEventArgs e)
    {
        if (!cliente.TienePermiso(Permisos.StockConsultar) || ContenidoCatalogo.Content is VistaStock)
            return;
        VistaResumen.Visibility = Visibility.Collapsed;
        VistaEmpleados.Visibility = Visibility.Collapsed;
        var nueva = vistaStock is null;
        vistaStock ??= new VistaStock();
        ContenidoCatalogo.Content = vistaStock;
        ContenidoCatalogo.Visibility = Visibility.Visible;
        if (nueva)
            await vistaStock.CargarAsync(cliente);
    }

    private async void NavVentas_Click(object sender, RoutedEventArgs e)
    {
        if (!cliente.TienePermiso(Permisos.VentasCrear) || ContenidoCatalogo.Content is VistaVentas)
            return;

        VistaResumen.Visibility = Visibility.Collapsed;
        VistaEmpleados.Visibility = Visibility.Collapsed;
        var nueva = vistaVentas is null;
        vistaVentas ??= new VistaVentas();
        ContenidoCatalogo.Content = vistaVentas;
        ContenidoCatalogo.Visibility = Visibility.Visible;
        if (nueva)
            await vistaVentas.CargarAsync(cliente, Path.GetDirectoryName(ArchivoDireccion)!);
    }

    private void CerrarCatalogo()
    {
        ContenidoCatalogo.Visibility = Visibility.Collapsed;
        ContenidoCatalogo.Content = null;
    }

    private void MostrarPanel(UIElement panelActivo)
    {
        PanelConexion.Visibility = panelActivo == PanelConexion ? Visibility.Visible : Visibility.Collapsed;
        PanelInicializar.Visibility = panelActivo == PanelInicializar ? Visibility.Visible : Visibility.Collapsed;
        PanelLogin.Visibility = panelActivo == PanelLogin ? Visibility.Visible : Visibility.Collapsed;
        PanelTrabajo.Visibility = panelActivo == PanelTrabajo ? Visibility.Visible : Visibility.Collapsed;
        if (panelActivo != PanelTrabajo)
        {
            CerrarCatalogo();
            vistaStock = null;
            vistaVentas = null;
        }
    }
}

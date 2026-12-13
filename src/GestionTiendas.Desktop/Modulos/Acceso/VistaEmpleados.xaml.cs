using System.Windows;
using System.Windows.Controls;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop.Modulos.Acceso;

public partial class VistaEmpleados : UserControl
{
    private ClienteServicio? cliente;
    private EmpleadoResumen? seleccionado;

    public VistaEmpleados()
    {
        InitializeComponent();
    }

    public async Task CargarAsync(ClienteServicio clienteServicio)
    {
        cliente = clienteServicio;
        await RefrescarListaAsync();
    }

    private async Task RefrescarListaAsync(int? seleccionarId = null)
    {
        if (cliente is null)
        {
            return;
        }

        MensajeEstado.Text = "Cargando empleados…";
        var resultado = await cliente.ListarEmpleadosAsync();
        if (!resultado.Ok || resultado.Datos is null)
        {
            MensajeEstado.Text = resultado.Error ?? "No se pudo cargar la lista de empleados.";
            return;
        }

        var filas = resultado.Datos.Select(e => new FilaEmpleado(e)).ToList();
        ListaEmpleados.ItemsSource = filas;

        if (seleccionarId.HasValue)
        {
            ListaEmpleados.SelectedItem = filas.FirstOrDefault(f => f.Datos.Id == seleccionarId.Value);
        }
        else if (filas.Count > 0)
        {
            ListaEmpleados.SelectedIndex = 0;
        }
        else
        {
            PrepararNuevoEmpleado();
        }

        MensajeEstado.Text = $"Empleados registrados: {filas.Count}.";
    }

    private void NuevoEmpleado_Click(object sender, RoutedEventArgs e)
    {
        ListaEmpleados.SelectedItem = null;
        PrepararNuevoEmpleado();
        NombreEmpleado.Focus();
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e)
    {
        await RefrescarListaAsync(seleccionado?.Id);
    }

    private void ListaEmpleados_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListaEmpleados.SelectedItem is not FilaEmpleado fila)
        {
            return;
        }

        CargarFormulario(fila.Datos);
    }

    private void PrepararNuevoEmpleado()
    {
        seleccionado = null;
        TituloFicha.Text = "Nuevo empleado";
        NombreEmpleado.Text = string.Empty;
        TelefonoEmpleado.Text = string.Empty;
        EmpleadoActivo.IsChecked = true;
        EmpleadoActivo.IsEnabled = false;
        PanelCuenta.Visibility = Visibility.Collapsed;
    }

    private void CargarFormulario(EmpleadoResumen empleado)
    {
        seleccionado = empleado;
        TituloFicha.Text = $"Editar ficha #{empleado.Id}";
        NombreEmpleado.Text = empleado.Nombre;
        TelefonoEmpleado.Text = empleado.Telefono ?? string.Empty;
        EmpleadoActivo.IsChecked = empleado.Activo;
        EmpleadoActivo.IsEnabled = true;

        PanelCuenta.Visibility = Visibility.Visible;
        ContrasenaCuenta.Password = string.Empty;

        if (empleado.Cuenta is null)
        {
            TituloCuenta.Text = "Alta de cuenta de acceso";
            NombreUsuario.Text = string.Empty;
            NombreUsuario.IsEnabled = true;
            SeleccionarRol(RolesAcceso.Vendedor);
            EtiquetaContrasena.Content = "Contraseña (mínimo 8 caracteres)";
            CuentaActiva.IsChecked = true;
            CuentaActiva.IsEnabled = false;
            GuardarCuenta.Content = "Crear _cuenta";
        }
        else
        {
            TituloCuenta.Text = "Cuenta de acceso existente";
            NombreUsuario.Text = empleado.Cuenta.NombreUsuario;
            NombreUsuario.IsEnabled = false;
            SeleccionarRol(empleado.Cuenta.RolCodigo);
            EtiquetaContrasena.Content = "Nueva contraseña (opcional, mínimo 8 caracteres)";
            CuentaActiva.IsChecked = empleado.Cuenta.Activo;
            CuentaActiva.IsEnabled = true;
            GuardarCuenta.Content = "Guardar _cuenta";
        }
    }

    private void SeleccionarRol(string codigoRol)
    {
        foreach (var item in RolCuenta.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag?.ToString(), codigoRol, StringComparison.OrdinalIgnoreCase))
            {
                RolCuenta.SelectedItem = item;
                return;
            }
        }

        RolCuenta.SelectedIndex = 0;
    }

    private string ObtenerRolSeleccionado() =>
        (RolCuenta.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? RolesAcceso.Vendedor;

    private async void GuardarFicha_Click(object sender, RoutedEventArgs e)
    {
        if (cliente is null)
        {
            return;
        }

        GuardarFicha.IsEnabled = false;
        try
        {
            ResultadoApi<EmpleadoResumen> resultado;
            if (seleccionado is null)
            {
                resultado = await cliente.CrearEmpleadoAsync(
                    new SolicitudCrearEmpleado(NombreEmpleado.Text, TelefonoEmpleado.Text));
            }
            else
            {
                resultado = await cliente.ActualizarEmpleadoAsync(
                    seleccionado.Id,
                    new SolicitudActualizarEmpleado(
                        NombreEmpleado.Text,
                        TelefonoEmpleado.Text,
                        EmpleadoActivo.IsChecked == true));
            }

            if (!resultado.Ok || resultado.Datos is null)
            {
                MensajeEstado.Text = resultado.Error ?? "No se pudo guardar la ficha.";
                return;
            }

            await RefrescarListaAsync(resultado.Datos.Id);
            MensajeEstado.Text = "Ficha de empleado guardada.";
        }
        finally
        {
            GuardarFicha.IsEnabled = true;
        }
    }

    private async void GuardarCuenta_Click(object sender, RoutedEventArgs e)
    {
        if (cliente is null || seleccionado is null)
        {
            return;
        }

        GuardarCuenta.IsEnabled = false;
        try
        {
            ResultadoApi<EmpleadoResumen> resultado;
            if (seleccionado.Cuenta is null)
            {
                resultado = await cliente.CrearCuentaAsync(
                    seleccionado.Id,
                    new SolicitudCrearCuenta(NombreUsuario.Text, ContrasenaCuenta.Password, ObtenerRolSeleccionado()));
            }
            else
            {
                var nuevaClave = string.IsNullOrEmpty(ContrasenaCuenta.Password) ? null : ContrasenaCuenta.Password;
                resultado = await cliente.ActualizarCuentaAsync(
                    seleccionado.Id,
                    new SolicitudActualizarCuenta(ObtenerRolSeleccionado(), CuentaActiva.IsChecked == true, nuevaClave));
            }

            if (!resultado.Ok || resultado.Datos is null)
            {
                MensajeEstado.Text = resultado.Error ?? "No se pudo guardar la cuenta.";
                return;
            }

            ContrasenaCuenta.Password = string.Empty;
            await RefrescarListaAsync(resultado.Datos.Id);
            MensajeEstado.Text = "Cuenta de acceso guardada.";
        }
        finally
        {
            GuardarCuenta.IsEnabled = true;
        }
    }

    private sealed class FilaEmpleado(EmpleadoResumen datos)
    {
        public EmpleadoResumen Datos { get; } = datos;
        public string Nombre => Datos.Nombre;
        public string TelefonoTexto => string.IsNullOrWhiteSpace(Datos.Telefono) ? "—" : Datos.Telefono;
        public string EstadoTexto => Datos.Activo ? "Activo" : "Inactivo";
        public string UsuarioTexto => Datos.Cuenta is null ? "Sin cuenta" : Datos.Cuenta.NombreUsuario;
        public string RolTexto => Datos.Cuenta is null ? "—" : $"{Datos.Cuenta.RolNombre}{(Datos.Cuenta.Activo ? "" : " (inactiva)")}";
    }
}


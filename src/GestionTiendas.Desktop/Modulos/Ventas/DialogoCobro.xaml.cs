using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GestionTiendas.Contratos.Ventas;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop.Modulos.Ventas;

public partial class DialogoCobro : Window
{
    private sealed record OpcionPago(string Nombre, string Codigo);
    private readonly ClienteServicio servicio;
    private readonly Guid terminalId;
    private readonly SolicitudCalculoCarrito carrito;
    private readonly decimal total;
    private bool ocupado;

    public VentaConfirmada? Venta { get; private set; }
    public SolicitudConfirmarVenta? Pendiente { get; private set; }

    public DialogoCobro(ClienteServicio servicio, Guid terminalId, SolicitudCalculoCarrito carrito,
        decimal total, SolicitudConfirmarVenta? pendiente)
    {
        this.servicio = servicio;
        this.terminalId = terminalId;
        this.carrito = carrito;
        this.total = total;
        Pendiente = pendiente;
        InitializeComponent();
        Total.Text = VistaVentas.Monto(total);
        Medio.ItemsSource = new OpcionPago[]
        {
            new("Efectivo", MediosContado.Efectivo), new("Transferencia", MediosContado.Transferencia),
            new("Billetera", MediosContado.Billetera)
        };
        Medio.SelectedIndex = pendiente?.Medio switch
        {
            MediosContado.Transferencia => 1,
            MediosContado.Billetera => 2,
            _ => 0
        };
        Recibido.Text = (pendiente?.Recibido ?? total).ToString("0", CultureInfo.InvariantCulture);
        ActualizarEstadoPago();
        if (pendiente is not null)
            Estado.Text = "El resultado del cobro está pendiente. Reintentá la misma operación.";
        Loaded += (_, _) => Recibido.SelectAll();
        Closing += (_, e) => e.Cancel = ocupado;
    }

    private bool EsEfectivo => (Medio.SelectedItem as OpcionPago)?.Codigo == MediosContado.Efectivo;

    private void Medio_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DatosEfectivo is not null)
            DatosEfectivo.Visibility = EsEfectivo ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Recibido_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (Vuelto is not null)
            Vuelto.Text = LeerRecibido(out var monto) && monto >= total ? $"Vuelto   {VistaVentas.Monto(monto - total)}" : "";
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => Close();

    private async void Confirmar_Click(object sender, RoutedEventArgs e)
    {
        if (ocupado)
            return;

        var solicitud = Pendiente;
        if (solicitud is null)
        {
            var medio = (Medio.SelectedItem as OpcionPago)?.Codigo;
            decimal? recibido = null;
            if (EsEfectivo)
            {
                if (!LeerRecibido(out var monto) || monto < total)
                {
                    Estado.Text = "Ingresá el efectivo recibido, por lo menos el total.";
                    return;
                }
                recibido = monto;
            }
            solicitud = new SolicitudConfirmarVenta(carrito.CarritoId, terminalId, carrito, medio!, recibido);
        }

        if (DatosGerente.Visibility == Visibility.Visible)
        {
            if (string.IsNullOrWhiteSpace(UsuarioGerente.Text) || string.IsNullOrEmpty(ClaveGerente.Password))
            {
                Estado.Text = "Ingresá el usuario y la contraseña del Gerente.";
                return;
            }
            solicitud = solicitud with { Autorizacion = new CredencialesGerente(UsuarioGerente.Text, ClaveGerente.Password) };
        }

        ocupado = true;
        ActualizarEstadoPago();
        Estado.Text = "Confirmando el cobro…";
        var resultado = await servicio.GuardarFichaAsync<VentaConfirmada>(RutasVentas.Confirmar, null, solicitud);
        ClaveGerente.Clear();
        ocupado = false;

        if (resultado.Ok && resultado.Datos is { } venta)
        {
            Pendiente = null;
            Venta = venta;
            DialogResult = true;
            return;
        }

        if (resultado.CodigoHttp is null || (int)resultado.CodigoHttp >= 500 || resultado.Ok)
        {
            Pendiente = solicitud with { Autorizacion = null };
            DatosGerente.Visibility = Visibility.Collapsed;
            Estado.Text = "El resultado del cobro está pendiente. Reintentá esta operación para recuperar la respuesta.";
        }
        else
        {
            var codigo = (int)resultado.CodigoHttp;
            // Si un reintento perdió su sesión, una respuesta de acceso no establece el estado del cobro original.
            if (codigo is not (401 or 403))
                Pendiente = null;
            Estado.Text = resultado.Error;
            if (codigo == 422 || (codigo == 403 && solicitud.Autorizacion is not null))
                DatosGerente.Visibility = Visibility.Visible;
        }
        ActualizarEstadoPago();
        if (DatosGerente.Visibility == Visibility.Visible)
            UsuarioGerente.Focus();
    }

    private bool LeerRecibido(out decimal monto) =>
        decimal.TryParse(Recibido.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out monto);

    private void ActualizarEstadoPago()
    {
        DatosPago.IsEnabled = !ocupado && Pendiente is null;
        DatosGerente.IsEnabled = !ocupado;
        Confirmar.IsEnabled = !ocupado;
        Cancelar.IsEnabled = !ocupado;
        Confirmar.Content = Pendiente is null ? "Confirmar _cobro" : "Reintentar _cobro";
    }
}

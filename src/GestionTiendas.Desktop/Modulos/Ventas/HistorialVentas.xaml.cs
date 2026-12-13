using System.Windows;
using System.Windows.Controls;
using GestionTiendas.Contratos.Ventas;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop.Modulos.Ventas;

public partial class HistorialVentas : Window
{
    private readonly ClienteServicio servicio;
    private readonly Guid terminal;
    private int pagina = 1;

    private sealed record Fila(VentaConfirmada Venta)
    {
        public string Texto => $"Venta #{Venta.Id} · {VistaVentas.Monto(Venta.Total)}\n{Venta.Fecha.LocalDateTime:g}";
    }

    public HistorialVentas(ClienteServicio servicio, Guid terminal)
    {
        this.servicio = servicio;
        this.terminal = terminal;
        InitializeComponent();
        Loaded += async (_, _) => await CargarAsync();
    }

    private async void Pagina_Click(object sender, RoutedEventArgs e)
    {
        pagina += sender == Anterior ? -1 : 1;
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        Anterior.IsEnabled = Siguiente.IsEnabled = false;
        Estado.Text = "Cargando…";
        Listado.ItemsSource = null;
        Detalle.Text = "";
        var respuesta = await servicio.ListarFichasAsync<VentaConfirmada>($"{RutasVentas.Terminales}/{terminal}/historial?pagina={pagina}");
        Pagina.Text = $"Página {pagina}";
        Anterior.IsEnabled = pagina > 1;
        if (!respuesta.Ok || respuesta.Datos is not { } ventas)
        {
            Estado.Text = respuesta.Error;
            return;
        }
        Listado.ItemsSource = ventas.Select(v => new Fila(v)).ToArray();
        Listado.SelectedIndex = ventas.Count > 0 ? 0 : -1;
        Siguiente.IsEnabled = ventas.Count == 50;
        Estado.Text = ventas.Count == 0 ? "No hay ventas en esta página." : "";
    }

    private void Listado_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Listado.SelectedItem is not Fila fila)
            return;
        var v = fila.Venta;
        var pago = v.Medio switch
        {
            MediosContado.Efectivo => $"Efectivo · recibido {VistaVentas.Monto(v.Recibido ?? 0)} · vuelto {VistaVentas.Monto(v.Vuelto)}",
            MediosContado.Transferencia => "Transferencia",
            _ => "Billetera"
        };
        var autorizacion = v.AutorizadaPor is null ? "" : $"\nAutorizó {v.AutorizadaPor}";
        Detalle.Text = $"Venta #{v.Id}\n{v.Fecha.LocalDateTime:g} · {v.Ubicacion}\nOperador {v.Operador}{autorizacion}\n\n" +
            string.Join("\n\n", v.Lineas.Select(l => $"{l.Producto} · {l.Cantidad:0.###} {l.Unidad}\n" +
                $"{VistaVentas.Monto(l.PrecioUnitario)} por {l.Unidad} · IVA {l.TasaIva} %\n" +
                $"Descuento {VistaVentas.Monto(l.Descuento)} · Importe {VistaVentas.Monto(l.Importe)}")) +
            $"\n\nIVA incluido {VistaVentas.Monto(v.Iva)}\nTotal {VistaVentas.Monto(v.Total)}\n{pago}";
    }
}

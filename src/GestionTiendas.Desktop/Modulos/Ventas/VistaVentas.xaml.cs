using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Contratos.Stock;
using GestionTiendas.Contratos.Ventas;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop.Modulos.Ventas;

public partial class VistaVentas : UserControl
{
    private static readonly CultureInfo CulturaVenta = CultureInfo.GetCultureInfo("es-PY");
    private Guid carritoId = Guid.NewGuid();
    private Guid terminalId;
    private TerminalVentas? terminal;
    private SolicitudConfirmarVenta? pendiente;
    private decimal totalCalculado;
    private ClienteServicio servicio = null!;
    private string? token;
    private string archivoTerminal = "";
    private decimal descuentoGeneral;
    private bool ocupado;
    private List<LineaVista> lineas = [];

    private sealed record ProductoVista(FichaProducto Ficha)
    {
        public string Texto => $"{Ficha.Nombre}   ·   {Monto(Ficha.PrecioLista)} / {Ficha.Unidad}";
    }

    private sealed record LineaVista(PrecioEnCarrito Precio, decimal Cantidad, decimal Descuento, decimal Importe)
    {
        public string Texto => $"{Precio.Nombre}   ·   {Cantidad:0.###} {Precio.Unidad} × {Monto(Precio.PrecioUnitario)}   ·   {Monto(Importe)}";
    }

    public VistaVentas() => InitializeComponent();

    public async Task CargarAsync(ClienteServicio cliente, string rutaPreferencias)
    {
        servicio = cliente;
        token = cliente.Token;
        archivoTerminal = Path.Combine(rutaPreferencias, "terminal-ventas.txt");
        ConfigurarUbicacion.Visibility = cliente.UsuarioActual?.RolCodigo == RolesAcceso.Gerente
            ? Visibility.Visible : Visibility.Collapsed;
        await EjecutarAsync(CargarUbicacionesAsync);
        Busqueda.Focus();
    }

    private async Task CargarUbicacionesAsync()
    {
        UbicacionActual.Text = "Ubicación de la terminal sin configurar";
        var resultado = await servicio.ListarFichasAsync<FichaUbicacion>(RutasStock.Ubicaciones);
        if (!resultado.Ok)
        {
            Estado.Text = resultado.Error;
            return;
        }

        var activas = (resultado.Datos ?? []).Where(u => u.Activo).ToList();
        Ubicaciones.ItemsSource = activas;
        try
        {
            if (!File.Exists(archivoTerminal))
                return;
            var datos = await File.ReadAllLinesAsync(archivoTerminal);
            if (datos.Length == 2 && datos[0] == servicio.DireccionBase?.AbsoluteUri && Guid.TryParse(datos[1], out terminalId))
            {
                var registrado = await servicio.ObtenerTerminalVentasAsync(terminalId);
                if (registrado.Datos is { } asignada)
                    MostrarUbicacion(asignada);
                else
                    Estado.Text = registrado.Error;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Estado.Text = "No se pudo leer la configuración de esta terminal.";
        }
    }

    private void ConfigurarUbicacion_Click(object sender, RoutedEventArgs e) =>
        PanelUbicacion.Visibility = PanelUbicacion.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private async void GuardarUbicacion_Click(object sender, RoutedEventArgs e)
    {
        if (pendiente is not null || servicio.UsuarioActual?.RolCodigo != RolesAcceso.Gerente || Ubicaciones.SelectedItem is not FichaUbicacion ubicacion)
        {
            Estado.Text = "Seleccioná una ubicación activa.";
            return;
        }

        await EjecutarAsync(async () =>
        {
            try
            {
                if (terminalId == Guid.Empty)
                {
                    terminalId = Guid.NewGuid();
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(archivoTerminal)!);
                        var temporal = archivoTerminal + ".tmp";
                        await File.WriteAllLinesAsync(temporal, [servicio.DireccionBase!.AbsoluteUri, terminalId.ToString("D")]);
                        File.Move(temporal, archivoTerminal, overwrite: true);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        terminalId = Guid.Empty;
                        throw;
                    }
                }

                var resultado = await servicio.AsignarTerminalVentasAsync(terminalId, ubicacion.Id);
                if (resultado.Datos is not { } asignada)
                {
                    Estado.Text = resultado.Error;
                    return;
                }

                MostrarUbicacion(asignada);
                PanelUbicacion.Visibility = Visibility.Collapsed;
                Estado.Text = "Ubicación guardada para esta terminal.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Estado.Text = "No se pudo guardar la configuración de esta terminal.";
            }
        });
    }

    private void MostrarUbicacion(TerminalVentas ubicacion)
    {
        terminal = ubicacion;
        Ubicaciones.SelectedItem = (Ubicaciones.ItemsSource as IEnumerable<FichaUbicacion>)?.FirstOrDefault(u => u.Id == ubicacion.UbicacionId);
        UbicacionActual.Text = ubicacion.Activa ? $"{ubicacion.Nombre} · {ubicacion.Codigo}" : "La ubicación configurada está inactiva";
        ActualizarEstadoCobro();
    }

    private void Historial_Click(object sender, RoutedEventArgs e)
    {
        if (terminalId != Guid.Empty)
            new HistorialVentas(servicio, terminalId) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void Cobrar_Click(object sender, RoutedEventArgs e)
    {
        if (ocupado || token != servicio.Token || (pendiente is null && (lineas.Count == 0 || terminal?.Activa != true)))
            return;

        var dialogo = new DialogoCobro(servicio, terminalId, Solicitud(lineas, descuentoGeneral), totalCalculado, pendiente)
            { Owner = Window.GetWindow(this) };
        dialogo.ShowDialog();
        pendiente = dialogo.Pendiente;
        if (dialogo.Venta is { } venta)
        {
            carritoId = Guid.NewGuid();
            // El carrito vacío ya no necesita un cálculo remoto después de confirmar.
            lineas = [];
            descuentoGeneral = 0;
            MostrarCarrito(new CarritoCalculado([], 0, 0, 0, 0, 0, 0, false), null);
            Estado.Text = venta.Medio == MediosContado.Efectivo
                ? $"Venta #{venta.Id} confirmada · Vuelto {Monto(venta.Vuelto)}"
                : $"Venta #{venta.Id} confirmada · {Monto(venta.Total)}";
            await Dispatcher.InvokeAsync(() => Busqueda.Focus());
        }
        else
        {
            ActualizarEstadoCobro();
            if (pendiente is not null)
                Estado.Text = "El resultado del cobro está pendiente. Usá Reintentar cobro.";
        }
    }

    private void ActualizarEstadoCobro()
    {
        EditorCarrito.IsEnabled = EditorDescuento.IsEnabled = pendiente is null;
        ConfigurarUbicacion.IsEnabled = PanelUbicacion.IsEnabled = pendiente is null;
        Historial.IsEnabled = terminalId != Guid.Empty && terminal is not null;
        Cobrar.IsEnabled = pendiente is not null || (terminal?.Activa == true && lineas.Count > 0);
        Cobrar.Content = pendiente is null ? "_Cobrar" : "_Reintentar cobro";
    }

    private async void Busqueda_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        await EjecutarAsync(() => BuscarAsync(agregarCodigoExacto: true));
    }

    private async void Buscar_Click(object sender, RoutedEventArgs e) =>
        await EjecutarAsync(() => BuscarAsync(agregarCodigoExacto: false));

    private async Task BuscarAsync(bool agregarCodigoExacto)
    {
        var texto = Busqueda.Text.Trim();
        Resultados.ItemsSource = null;
        if (texto.Length == 0)
        {
            Estado.Text = "Ingresá un nombre o código de producto.";
            return;
        }

        var resultado = await servicio.ListarFichasAsync<FichaProducto>(RutasCatalogo.Productos, texto);
        if (!resultado.Ok)
        {
            Estado.Text = resultado.Error;
            return;
        }

        var productos = (resultado.Datos ?? []).Where(p => p.Activo).Select(p => new ProductoVista(p)).ToList();
        Resultados.ItemsSource = productos;
        Resultados.SelectedIndex = productos.Count > 0 ? 0 : -1;
        if (agregarCodigoExacto && productos.FirstOrDefault(p => p.Ficha.Codigos.Contains(texto, StringComparer.Ordinal)) is { } exacto)
        {
            await AgregarAsync(exacto.Ficha);
            return;
        }
        Estado.Text = productos.Count == 0 ? "No se encontraron productos activos." : "";
    }

    private async void Agregar_Click(object sender, RoutedEventArgs e)
    {
        if (Resultados.SelectedItem is ProductoVista elegida)
            await EjecutarAsync(() => AgregarAsync(elegida.Ficha));
    }

    private async Task AgregarAsync(FichaProducto producto)
    {
        var nuevas = lineas.ToList();
        var indice = nuevas.FindIndex(l => l.Precio.ProductoId == producto.Id);
        if (indice >= 0)
            nuevas[indice] = nuevas[indice] with { Cantidad = nuevas[indice].Cantidad + 1m };
        else
        {
            var precio = await servicio.GuardarFichaAsync<PrecioEnCarrito>(RutasVentas.PreciosCarrito, null,
                new SolicitudPrecioCarrito(carritoId, producto.Id));
            if (!precio.Ok || precio.Datos is null)
            {
                Estado.Text = precio.Error;
                return;
            }
            nuevas.Add(new LineaVista(precio.Datos, 1m, 0m, precio.Datos.PrecioUnitario));
        }

        if (await CalcularAsync(nuevas, descuentoGeneral, producto.Id))
        {
            Busqueda.Clear();
            Resultados.ItemsSource = null;
            _ = Busqueda.Dispatcher.BeginInvoke(() => Busqueda.Focus());
        }
    }

    private void Carrito_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var seleccion = Carrito.SelectedItem as LineaVista;
        EditarLinea.IsEnabled = seleccion is not null;
        Cantidad.Text = seleccion?.Cantidad.ToString("0.###", CulturaVenta) ?? "";
        DescuentoLinea.Text = seleccion?.Descuento.ToString("0.##", CulturaVenta) ?? "";
    }

    private async void AplicarLinea_Click(object sender, RoutedEventArgs e)
    {
        if (Carrito.SelectedItem is not LineaVista seleccion)
            return;
        if (!LeerDecimal(Cantidad.Text, out var cantidad) || !LeerDecimal(DescuentoLinea.Text, out var descuento))
        {
            Estado.Text = "Ingresá una cantidad y un porcentaje válidos.";
            return;
        }

        var nuevas = lineas.Select(l => l == seleccion ? l with { Cantidad = cantidad, Descuento = descuento } : l).ToList();
        await EjecutarAsync(() => CalcularAsync(nuevas, descuentoGeneral, seleccion.Precio.ProductoId));
    }

    private async void Quitar_Click(object sender, RoutedEventArgs e)
    {
        if (Carrito.SelectedItem is LineaVista seleccion)
            await EjecutarAsync(() => CalcularAsync(lineas.Where(l => l != seleccion).ToList(), descuentoGeneral, null));
    }

    private async void AplicarGeneral_Click(object sender, RoutedEventArgs e)
    {
        if (!LeerDecimal(DescuentoGeneral.Text, out var descuento))
        {
            Estado.Text = "Ingresá un porcentaje válido.";
            return;
        }
        await EjecutarAsync(() => CalcularAsync(lineas, descuento, (Carrito.SelectedItem as LineaVista)?.Precio.ProductoId));
    }

    private async Task<bool> CalcularAsync(List<LineaVista> nuevas, decimal descuento, long? seleccionar)
    {
        var solicitud = Solicitud(nuevas, descuento);
        var resultado = await servicio.GuardarFichaAsync<CarritoCalculado>(RutasVentas.CalculoCarrito, null, solicitud);
        if (!resultado.Ok || resultado.Datos is not { } total)
        {
            Estado.Text = resultado.Error;
            return false;
        }

        lineas = nuevas.Zip(total.Lineas, (l, calculada) => l with { Importe = calculada.Importe }).ToList();
        descuentoGeneral = descuento;
        MostrarCarrito(total, seleccionar);
        Estado.Text = "";
        return true;
    }

    private SolicitudCalculoCarrito Solicitud(IEnumerable<LineaVista> lineasParaCalculo, decimal descuento) =>
        new(carritoId, lineasParaCalculo.Select(l => new LineaParaCalculo(l.Precio.PrecioProtegido, l.Cantidad, l.Descuento)).ToArray(), descuento);

    private void MostrarCarrito(CarritoCalculado total, long? seleccionar)
    {
        totalCalculado = total.Total;
        Carrito.ItemsSource = lineas;
        Carrito.SelectedItem = lineas.FirstOrDefault(l => l.Precio.ProductoId == seleccionar);
        DescuentoGeneral.Text = descuentoGeneral.ToString("0.##", CulturaVenta);
        Subtotal.Text = $"Subtotal   {Monto(total.Subtotal)}";
        Descuento.Text = $"Descuento   {Monto(total.Descuento)}";
        Iva.Text = $"IVA incluido   {Monto(total.Iva)}";
        AjusteRedondeo.Text = $"Redondeo   {Monto(total.AjusteRedondeo)}";
        AjusteRedondeo.Visibility = total.AjusteRedondeo == 0m ? Visibility.Collapsed : Visibility.Visible;
        Total.Text = Monto(total.Total);
        Autorizacion.Text = total.RequiereAutorizacionDescuento
            ? $"Este descuento supera el {total.TopeDescuentoVendedor:0.##} %. Se requiere autorización del Gerente." : "";
        ActualizarEstadoCobro();
    }

    private async Task EjecutarAsync(Func<Task> accion)
    {
        if (ocupado || token != servicio.Token)
            return;
        ocupado = true;
        Contenido.IsEnabled = false;
        try { await accion(); }
        finally
        {
            Contenido.IsEnabled = true;
            ocupado = false;
        }
    }

    private static bool LeerDecimal(string texto, out decimal valor) =>
        decimal.TryParse(texto.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out valor);

    internal static string Monto(decimal valor) => $"Gs. {valor.ToString("#,0.#####", CulturaVenta)}";
}

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Contratos.Stock;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop.Modulos.Stock;

public partial class VistaStock : UserControl
{
    private enum Modo { Existencias, Movimientos, Recepciones, Recibir, Ajustar }
    private sealed record Opcion(string Nombre, Modo Modo);
    private sealed record Linea(long ProductoId, decimal Cantidad, decimal Costo, string Texto);

    private readonly ObservableCollection<Linea> lineas = [];
    private List<FichaUbicacion> ubicaciones = [];
    private ClienteServicio servicio = null!;
    private string? sesion;
    private object? pendiente;
    private bool listo;
    private bool ocupado;
    private bool cargandoFiltro;
    private int pagina = 1;
    private Modo ModoActivo => ((Opcion)Seccion.SelectedItem).Modo;
    private bool EsEntrada => ModoActivo is Modo.Recibir or Modo.Ajustar;

    public VistaStock()
    {
        InitializeComponent();
        Detalle.ItemsSource = lineas;
    }

    public async Task CargarAsync(ClienteServicio cliente)
    {
        servicio = cliente;
        sesion = cliente.Token;
        var modos = new List<Opcion> { new("Existencias", Modo.Existencias), new("Movimientos", Modo.Movimientos) };
        if (cliente.TienePermiso(Permisos.ComprasRegistrar))
        {
            modos.Add(new("Recepciones", Modo.Recepciones));
            modos.Add(new("Recibir mercadería", Modo.Recibir));
        }
        if (cliente.TienePermiso(Permisos.StockAjustar))
            modos.Add(new("Ajustar stock", Modo.Ajustar));
        Seccion.ItemsSource = modos;
        Seccion.SelectedIndex = 0;
        listo = true;
        await EjecutarAsync(ActualizarModoAsync);
    }

    private async void Filtro_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!listo || cargandoFiltro)
            return;
        pagina = 1;
        if (sender == Seccion)
        {
            LimpiarBorrador();
            await EjecutarAsync(ActualizarModoAsync);
        }
        else if (!EsEntrada)
            await EjecutarAsync(LeerAsync);
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e)
    {
        if (pendiente is null)
            await EjecutarAsync(ActualizarModoAsync);
    }

    private async void Pagina_Click(object sender, RoutedEventArgs e)
    {
        pagina += sender == PaginaAnterior ? -1 : 1;
        await EjecutarAsync(LeerAsync);
    }

    private async Task ActualizarModoAsync()
    {
        Estado.Text = "Cargando…";
        var ubicacionAnterior = (Ubicacion.SelectedItem as FichaUbicacion)?.Id;
        var resultado = await servicio.ListarFichasAsync<FichaUbicacion>(RutasStock.Ubicaciones);
        if (!resultado.Ok || resultado.Datos is null)
        {
            Estado.Text = resultado.Error;
            return;
        }
        ubicaciones = resultado.Datos;
        PrepararUbicaciones(ubicacionAnterior);
        Listado.Visibility = EsEntrada ? Visibility.Collapsed : Visibility.Visible;
        Formulario.Visibility = EsEntrada ? Visibility.Visible : Visibility.Collapsed;
        Navegacion.Visibility = ModoActivo is Modo.Movimientos or Modo.Recepciones
            ? Visibility.Visible : Visibility.Collapsed;
        if (!EsEntrada)
        {
            await LeerAsync();
            return;
        }

        var recibir = ModoActivo == Modo.Recibir;
        DatosProveedor.Visibility = DatosCosto.Visibility = recibir ? Visibility.Visible : Visibility.Collapsed;
        EtiquetaReferencia.Content = recibir ? "Documento del proveedor (opcional)" : "Motivo del ajuste";
        Referencia.MaxLength = recibir ? 80 : 240;
        EtiquetaCantidad.Content = recibir ? "Cantidad" : "Cantidad a sumar o restar";
        Confirmar.Content = recibir ? "_Confirmar recepción" : "_Confirmar ajuste";
        Confirmar.IsEnabled = false;
        var productos = await servicio.ListarFichasAsync<FichaProducto>(RutasCatalogo.Productos);
        if (!productos.Ok || productos.Datos is null)
        {
            Estado.Text = productos.Error;
            return;
        }
        Producto.ItemsSource = productos.Datos.Where(p => p.Activo);
        if (recibir)
        {
            var proveedores = await servicio.ListarFichasAsync<FichaProveedor>(RutasCatalogo.Proveedores);
            if (!proveedores.Ok || proveedores.Datos is null)
            {
                Estado.Text = proveedores.Error;
                return;
            }
            Proveedor.ItemsSource = proveedores.Datos.Where(p => p.Activo);
        }
        Confirmar.IsEnabled = true;
        Estado.Text = "";
    }

    private void PrepararUbicaciones(long? seleccion)
    {
        List<FichaUbicacion> opciones = EsEntrada
            ? ubicaciones.Where(u => u.Activo).ToList()
            : [new(0, "", "Todas las ubicaciones", true), .. ubicaciones];
        cargandoFiltro = true;
        Ubicacion.ItemsSource = opciones;
        Ubicacion.SelectedItem = opciones.FirstOrDefault(u => u.Id == seleccion)
            ?? (EsEntrada && opciones.Count != 1 ? null : opciones.FirstOrDefault());
        cargandoFiltro = false;
    }

    private async Task LeerAsync()
    {
        var id = (Ubicacion.SelectedItem as FichaUbicacion)?.Id;
        var filtro = id is > 0 ? $"?ubicacionId={id}" : "";
        var filtroHistorial = id is > 0 ? $"{filtro}&pagina={pagina}" : $"?pagina={pagina}";
        switch (ModoActivo)
        {
            case Modo.Existencias:
                await MostrarAsync<SaldoStock>(RutasStock.Existencias + filtro,
                    s => $"{s.Producto}  ·  {s.Ubicacion}\n{s.Cantidad:0.###} {s.Unidad}");
                break;
            case Modo.Movimientos:
                await MostrarAsync<MovimientoInventario>(RutasStock.Movimientos + filtroHistorial,
                    m => $"{m.Producto}  ·  {m.Ubicacion}  ·  {m.CantidadDelta:+0.###;-0.###} {m.Unidad}\n" +
                        $"{m.Fecha.LocalDateTime:g}  ·  {m.Origen} #{m.OrigenId}  ·  {m.Referencia}  ·  {m.RegistradoPor}");
                break;
            case Modo.Recepciones:
                await MostrarAsync<RecepcionRegistrada>(RutasStock.Recepciones + filtroHistorial,
                    r => $"Recepción #{r.Id}  ·  {r.Proveedor}  ·  {r.Ubicacion}  ·  {r.Fecha.LocalDateTime:g}\n" +
                        (r.DocumentoProveedor is null ? "" : $"Documento {r.DocumentoProveedor}\n") +
                        string.Join("\n", r.Lineas.Select(l => $"{l.Producto}  ·  {l.Cantidad:0.###} {l.Unidad}  ·  Gs. {l.CostoUnitario:0.###} por unidad con IVA")));
                break;
        }
    }

    private async Task MostrarAsync<T>(string ruta, Func<T, string> formatear)
    {
        Estado.Text = "Cargando…";
        PaginaAnterior.IsEnabled = pagina > 1;
        PaginaSiguiente.IsEnabled = false;
        EtiquetaPagina.Text = $"Página {pagina}";
        Listado.ItemsSource = null;
        var resultado = await servicio.ListarFichasAsync<T>(ruta);
        if (!resultado.Ok || resultado.Datos is null)
        {
            Estado.Text = resultado.Error;
            return;
        }
        Listado.ItemsSource = resultado.Datos.Select(formatear).ToList();
        PaginaSiguiente.IsEnabled = resultado.Datos.Count == RutasStock.TamanoPagina && pagina < RutasStock.UltimaPagina;
        Estado.Text = resultado.Datos.Count == 0 ? "No hay registros para esta ubicación." : "";
    }

    private void Agregar_Click(object sender, RoutedEventArgs e)
    {
        var recibir = ModoActivo == Modo.Recibir;
        decimal costo = 0;
        if (Producto.SelectedItem is not FichaProducto producto || !LeerDecimal(Cantidad.Text, out var cantidad)
            || (recibir && cantidad <= 0) || !UnidadesCatalogo.AdmiteCantidad(producto.Unidad, cantidad < 0 ? -cantidad : cantidad)
            || (recibir && (!LeerDecimal(Costo.Text, out costo) || costo < 0 || decimal.Round(costo, 3) != costo)))
        {
            Estado.Text = "Elegí un producto e ingresá una cantidad válida para su unidad. Para compras, ingresá también el costo con IVA.";
            return;
        }
        if (lineas.Any(l => l.ProductoId == producto.Id))
        {
            Estado.Text = "El producto ya está en la lista. Quitá su línea para cargarla nuevamente.";
            return;
        }
        var texto = $"{producto.Nombre}  ·  {cantidad:0.###} {producto.Unidad}";
        if (recibir) texto += $"  ·  Gs. {costo:0.###} por unidad";
        lineas.Add(new Linea(producto.Id, cantidad, costo, texto));
        Cantidad.Clear();
        Costo.Clear();
        Producto.SelectedIndex = -1;
        Estado.Text = "";
    }

    private void Quitar_Click(object sender, RoutedEventArgs e)
    {
        if (Detalle.SelectedItem is Linea linea)
            lineas.Remove(linea);
    }

    private async void Confirmar_Click(object sender, RoutedEventArgs e)
    {
        if (pendiente is null)
        {
            if (Ubicacion.SelectedItem is not FichaUbicacion ubicacion || lineas.Count == 0)
            {
                Estado.Text = "Elegí una ubicación y agregá al menos una línea.";
                return;
            }
            if (ModoActivo == Modo.Recibir)
            {
                if (Proveedor.SelectedItem is not FichaProveedor proveedor)
                {
                    Estado.Text = "Elegí un proveedor.";
                    return;
                }
                pendiente = new SolicitudRecepcion(Guid.NewGuid(), ubicacion.Id, proveedor.Id, Referencia.Text,
                    lineas.Select(l => new LineaRecepcion(l.ProductoId, l.Cantidad, l.Costo)).ToArray());
            }
            else
            {
                if (string.IsNullOrWhiteSpace(Referencia.Text))
                {
                    Estado.Text = "Ingresá el motivo del ajuste.";
                    return;
                }
                pendiente = new SolicitudAjuste(Guid.NewGuid(), ubicacion.Id, Referencia.Text,
                    lineas.Select(l => new LineaAjuste(l.ProductoId, l.Cantidad)).ToArray());
            }
        }

        await EjecutarAsync(async () =>
        {
            Estado.Text = "Confirmando…";
            if (pendiente is SolicitudRecepcion recepcion)
            {
                var res = await servicio.GuardarFichaAsync<RecepcionRegistrada>(RutasStock.Recepciones, null, recepcion);
                TerminarConfirmacion(res.Ok && res.Datos is not null, res.CodigoHttp, res.Error, $"Recepción #{res.Datos?.Id} registrada.");
            }
            else if (pendiente is SolicitudAjuste ajuste)
            {
                var res = await servicio.GuardarFichaAsync<AjusteRegistrado>(RutasStock.Ajustes, null, ajuste);
                TerminarConfirmacion(res.Ok && res.Datos is not null, res.CodigoHttp, res.Error, $"Ajuste #{res.Datos?.Id} registrado.");
            }
        });
    }

    private void TerminarConfirmacion(bool ok, System.Net.HttpStatusCode? codigo, string? error, string confirmado)
    {
        if (ok) LimpiarBorrador();
        else if ((int?)codigo is >= 400 and < 500) pendiente = null;
        var reintentar = pendiente is not null;
        Entrada.IsEnabled = Seccion.IsEnabled = Ubicacion.IsEnabled = !reintentar;
        Confirmar.Content = reintentar ? "_Reintentar confirmación"
            : ModoActivo == Modo.Recibir ? "_Confirmar recepción" : "_Confirmar ajuste";
        Estado.Text = ok ? confirmado : reintentar
            ? "No se pudo confirmar el resultado. Reintentá la misma operación." : error;
    }

    private void LimpiarBorrador()
    {
        pendiente = null;
        lineas.Clear();
        Referencia.Clear();
        Cantidad.Clear();
        Costo.Clear();
        Producto.SelectedIndex = -1;
        Proveedor.SelectedIndex = -1;
    }

    private async Task EjecutarAsync(Func<Task> accion)
    {
        if (ocupado || sesion != servicio.Token)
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
        decimal.TryParse(texto.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out valor);
}

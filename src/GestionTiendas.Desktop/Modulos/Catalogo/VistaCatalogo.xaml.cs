using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Desktop.Servicios;

namespace GestionTiendas.Desktop.Modulos.Catalogo;

public partial class VistaCatalogo : UserControl
{
    private ClienteServicio servicio = null!;
    private string? sesion;
    private bool cargandoSecciones;
    private bool ocupado;
    private long? fichaId;

    private SeccionCatalogo SeccionActiva => (SeccionCatalogo)Seccion.SelectedItem;
    private bool PuedeGuardar => servicio.TienePermiso(SeccionActiva.PermisoEdicion);

    public VistaCatalogo()
    {
        InitializeComponent();
        Unidad.ItemsSource = new[]
        {
            new Opcion<string>("Unidad", UnidadesCatalogo.Unidad),
            new Opcion<string>("Kilogramo", UnidadesCatalogo.Kilogramo),
            new Opcion<string>("Litro", UnidadesCatalogo.Litro),
            new Opcion<string>("Metro", UnidadesCatalogo.Metro)
        };
        TasaIva.ItemsSource = new[]
        {
            new Opcion<int>("10 %", 10), new Opcion<int>("5 %", 5), new Opcion<int>("Exento", 0)
        };
    }

    public async Task CargarAsync(ClienteServicio cliente)
    {
        servicio = cliente;
        sesion = cliente.Token;
        var secciones = new List<SeccionCatalogo>();
        if (cliente.TienePermiso(Permisos.StockConsultar))
            secciones.Add(new("Productos", "producto", RutasCatalogo.Productos, Permisos.CatalogoGestionar));
        if (cliente.TienePermiso(Permisos.ClientesConsultar))
            secciones.Add(new("Clientes", "cliente", RutasCatalogo.Clientes, Permisos.ClientesGestionar));
        if (cliente.TienePermiso(Permisos.CatalogoGestionar))
        {
            secciones.Add(new("Categorías", "categoría", RutasCatalogo.Categorias, Permisos.CatalogoGestionar));
            secciones.Add(new("Proveedores", "proveedor", RutasCatalogo.Proveedores, Permisos.CatalogoGestionar));
            secciones.Add(new("Ubicaciones", "ubicación", RutasCatalogo.Ubicaciones, Permisos.CatalogoGestionar));
        }

        cargandoSecciones = true;
        Seccion.ItemsSource = secciones;
        Seccion.SelectedIndex = 0;
        cargandoSecciones = false;
        if (secciones.Count > 0)
            await EjecutarAsync(CambiarSeccionAsync);
    }

    private async void Seccion_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!cargandoSecciones && Seccion.SelectedItem is SeccionCatalogo)
            await EjecutarAsync(CambiarSeccionAsync);
    }

    private async Task CambiarSeccionAsync()
    {
        Busqueda.Clear();
        Fichas.ItemsSource = null;
        var ruta = SeccionActiva.Ruta;
        CamposProducto.Visibility = Visibilidad(ruta == RutasCatalogo.Productos);
        CamposCliente.Visibility = Visibilidad(ruta == RutasCatalogo.Clientes);
        CamposContacto.Visibility = Visibilidad(ruta is RutasCatalogo.Clientes or RutasCatalogo.Proveedores);
        CamposUbicacion.Visibility = Visibilidad(ruta == RutasCatalogo.Ubicaciones);
        Nueva.Visibility = Guardar.Visibility = Visibilidad(PuedeGuardar);
        Formulario.IsEnabled = PuedeGuardar;
        LimpiarFicha();

        if (ruta == RutasCatalogo.Productos)
        {
            Categoria.ItemsSource = new[] { new FichaCategoria(0, "Sin categoría", true) };
            Categoria.SelectedIndex = 0;
            var categorias = await servicio.ListarFichasAsync<FichaCategoria>(RutasCatalogo.Categorias);
            if (!categorias.Ok || categorias.Datos is null)
            {
                MostrarError(categorias.Error);
                Guardar.IsEnabled = false;
                return;
            }
            Categoria.ItemsSource = new[] { new FichaCategoria(0, "Sin categoría", true) }.Concat(categorias.Datos);
            Categoria.SelectedIndex = 0;
        }
        Guardar.IsEnabled = true;
        await BuscarAsync();
    }

    private async void Buscar_Click(object sender, RoutedEventArgs e) => await EjecutarAsync(() => BuscarAsync());

    private async void Busqueda_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await EjecutarAsync(() => BuscarAsync());
        }
    }

    private async Task BuscarAsync(long? seleccionar = null)
    {
        var filas = SeccionActiva.Ruta switch
        {
            RutasCatalogo.Productos => await ListarAsync<FichaProducto>(x => new(x.Id, x.Nombre,
                string.Join(", ", x.Codigos), x.Activo, x)),
            RutasCatalogo.Categorias => await ListarAsync<FichaCategoria>(x => new(x.Id, x.Nombre, "", x.Activo, x)),
            RutasCatalogo.Clientes => await ListarAsync<FichaCliente>(x => new(x.Id, x.Nombre,
                x.Telefono ?? x.Documento ?? "", x.Activo, x)),
            RutasCatalogo.Proveedores => await ListarAsync<FichaProveedor>(x => new(x.Id, x.Nombre,
                x.Telefono ?? x.Documento ?? "", x.Activo, x)),
            _ => await ListarAsync<FichaUbicacion>(x => new(x.Id, x.Nombre, x.Codigo, x.Activo, x))
        };
        if (filas is null || sesion != servicio.Token)
            return;

        LimpiarFicha();
        Fichas.ItemsSource = filas;
        Fichas.SelectedItem = filas.FirstOrDefault(x => x.Id == seleccionar) ?? filas.FirstOrDefault();
        if (Fichas.SelectedItem is not null)
            Fichas.ScrollIntoView(Fichas.SelectedItem);
        Estado.Text = filas.Count == 0 ? "No hay fichas para mostrar." : $"{filas.Count} ficha(s).";
    }

    private async Task<List<Fila>?> ListarAsync<T>(Func<T, Fila> convertir)
    {
        var resultado = await servicio.ListarFichasAsync<T>(SeccionActiva.Ruta, Busqueda.Text);
        if (resultado.Ok && resultado.Datos is not null)
            return resultado.Datos.Select(convertir).ToList();
        MostrarError(resultado.Error);
        return null;
    }

    private void Nueva_Click(object sender, RoutedEventArgs e)
    {
        if (!PuedeGuardar)
            return;
        Fichas.SelectedItem = null;
        LimpiarFicha();
        Estado.Text = "";
        Nombre.Focus();
    }

    private void Ficha_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Fichas.SelectedItem is not Fila fila)
            return;

        LimpiarFicha();
        fichaId = fila.Id;
        TituloFicha.Text = PuedeGuardar ? "Editar ficha" : "Detalle de la ficha";
        Nombre.Text = fila.Nombre;
        Activo.IsChecked = fila.Activo;

        switch (fila.Ficha)
        {
            case FichaProducto producto:
                Codigos.Text = string.Join(Environment.NewLine, producto.Codigos);
                Categoria.SelectedValue = producto.CategoriaId ?? 0L;
                Unidad.SelectedValue = producto.Unidad;
                Precio.Text = producto.PrecioLista.ToString("0", CultureInfo.InvariantCulture);
                TasaIva.SelectedValue = producto.TasaIva;
                break;
            case FichaCliente cliente:
                Documento.Text = cliente.Documento ?? "";
                Telefono.Text = cliente.Telefono ?? "";
                Correo.Text = cliente.CorreoElectronico ?? "";
                Referencia.Text = cliente.DireccionReferencia ?? "";
                break;
            case FichaProveedor proveedor:
                Documento.Text = proveedor.Documento ?? "";
                Telefono.Text = proveedor.Telefono ?? "";
                break;
            case FichaUbicacion ubicacion:
                CodigoUbicacion.Text = ubicacion.Codigo;
                break;
        }
    }

    private void LimpiarFicha()
    {
        fichaId = null;
        TituloFicha.Text = PuedeGuardar ? $"Alta de {SeccionActiva.Singular}" : "Seleccioná una ficha";
        Nombre.Clear();
        Documento.Clear();
        Telefono.Clear();
        Correo.Clear();
        Referencia.Clear();
        CodigoUbicacion.Clear();
        Codigos.Clear();
        Categoria.SelectedIndex = 0;
        Unidad.SelectedValue = UnidadesCatalogo.Unidad;
        Precio.Clear();
        TasaIva.SelectedValue = 10;
        Activo.IsChecked = true;
    }

    private async void Guardar_Click(object sender, RoutedEventArgs e) => await EjecutarAsync(GuardarAsync);

    private async Task GuardarAsync()
    {
        if (!PuedeGuardar)
            return;

        var activo = Activo.IsChecked == true;
        long? id;
        switch (SeccionActiva.Ruta)
        {
            case RutasCatalogo.Productos:
                if (!decimal.TryParse(Precio.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var precio)
                    || Unidad.SelectedValue is not string unidad || TasaIva.SelectedValue is not int iva)
                {
                    MostrarError("Ingresá el precio en guaraníes enteros, sin separadores, y elegí unidad e IVA.");
                    return;
                }
                var categoriaId = Categoria.SelectedValue is long valor && valor != 0 ? valor : (long?)null;
                var codigos = Codigos.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                id = await GuardarFichaAsync<FichaProducto>(
                    new SolicitudProducto(Nombre.Text, categoriaId, unidad, precio, iva, codigos, activo), x => x.Id);
                break;
            case RutasCatalogo.Categorias:
                id = await GuardarFichaAsync<FichaCategoria>(new SolicitudCategoria(Nombre.Text, activo), x => x.Id);
                break;
            case RutasCatalogo.Clientes:
                id = await GuardarFichaAsync<FichaCliente>(
                    new SolicitudCliente(Nombre.Text, Documento.Text, Telefono.Text, Referencia.Text, Correo.Text, activo), x => x.Id);
                break;
            case RutasCatalogo.Proveedores:
                id = await GuardarFichaAsync<FichaProveedor>(
                    new SolicitudProveedor(Nombre.Text, Documento.Text, Telefono.Text, activo), x => x.Id);
                break;
            default:
                id = await GuardarFichaAsync<FichaUbicacion>(new SolicitudUbicacion(CodigoUbicacion.Text, Nombre.Text, activo), x => x.Id);
                break;
        }

        if (id is null || sesion != servicio.Token)
            return;
        fichaId = id;
        Busqueda.Clear();
        Estado.Text = "Ficha guardada.";
        await BuscarAsync(id);
        if (Fichas.SelectedItem is Fila fila && fila.Id == id)
            Estado.Text = "Ficha guardada.";
    }

    private async Task<long?> GuardarFichaAsync<T>(object solicitud, Func<T, long> id)
    {
        var resultado = await servicio.GuardarFichaAsync<T>(SeccionActiva.Ruta, fichaId, solicitud);
        if (resultado.Ok && resultado.Datos is not null)
            return id(resultado.Datos);
        MostrarError(resultado.Error);
        return null;
    }

    private void Unidad_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Unidad.SelectedValue is string unidad)
        {
            var decimales = UnidadesCatalogo.DecimalesPermitidos(unidad);
            DetalleUnidad.Text = decimales == 0
                ? "Este producto se cuenta en unidades enteras."
                : $"Este producto admite cantidades de hasta {decimales} decimales.";
        }
    }

    private async Task EjecutarAsync(Func<Task> accion)
    {
        if (ocupado || sesion != servicio.Token)
            return;
        ocupado = true;
        Contenido.IsEnabled = false;
        Estado.Text = "Un momento…";
        try
        {
            await accion();
        }
        finally
        {
            Contenido.IsEnabled = true;
            ocupado = false;
        }
    }

    private void MostrarError(string? mensaje) => Estado.Text = mensaje ?? "No se pudo completar la operación.";
    private static Visibility Visibilidad(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private sealed record SeccionCatalogo(string Nombre, string Singular, string Ruta, string PermisoEdicion);
    private sealed record Opcion<T>(string Nombre, T Valor);
    private sealed record Fila(long Id, string Nombre, string Datos, bool Activo, object Ficha)
    {
        public string Detalle => Activo ? Datos : string.IsNullOrEmpty(Datos) ? "Inactiva" : $"{Datos} · Inactiva";
    }
}

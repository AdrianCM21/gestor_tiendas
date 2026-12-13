namespace GestionTiendas.Contratos.Catalogo;

public static class RutasCatalogo
{
    public const string Base = "/api/v1/catalogo";
    public const string Productos = Base + "/productos";
    public const string Categorias = Base + "/categorias";
    public const string Clientes = Base + "/clientes";
    public const string Proveedores = Base + "/proveedores";
    public const string Ubicaciones = Base + "/ubicaciones";
    public const string ProductoPorCodigo = Productos + "/por-codigo";
}

public static class UnidadesCatalogo
{
    public const string Unidad = "un";
    public const string Kilogramo = "kg";
    public const string Litro = "l";
    public const string Metro = "m";

    public static bool EsValida(string unidad) =>
        unidad is Unidad or Kilogramo or Litro or Metro;

    public static int DecimalesPermitidos(string unidad) => unidad == Unidad ? 0 : 3;

    public static bool AdmiteCantidad(string unidad, decimal cantidad) =>
        EsValida(unidad) && cantidad > 0 && decimal.Round(cantidad, DecimalesPermitidos(unidad)) == cantidad;
}

public sealed record FichaProducto(
    long Id, string Nombre, long? CategoriaId, string Unidad, decimal PrecioLista, int TasaIva,
    IReadOnlyList<string> Codigos, bool Activo);

public sealed record SolicitudProducto(
    string Nombre, long? CategoriaId, string Unidad, decimal PrecioLista, int TasaIva,
    IReadOnlyList<string> Codigos, bool Activo);

public sealed record FichaCategoria(long Id, string Nombre, bool Activo);
public sealed record SolicitudCategoria(string Nombre, bool Activo);

public sealed record FichaCliente(
    long Id, string Nombre, string? Documento, string? Telefono, string? DireccionReferencia,
    string? CorreoElectronico, bool Activo);

public sealed record SolicitudCliente(
    string Nombre, string? Documento, string? Telefono, string? DireccionReferencia,
    string? CorreoElectronico, bool Activo);

public sealed record FichaProveedor(long Id, string Nombre, string? Documento, string? Telefono, bool Activo);
public sealed record SolicitudProveedor(string Nombre, string? Documento, string? Telefono, bool Activo);

public sealed record FichaUbicacion(long Id, string Codigo, string Nombre, bool Activo);
public sealed record SolicitudUbicacion(string Codigo, string Nombre, bool Activo);

namespace GestionTiendas.Servicio.Modulos.Catalogo;

public sealed class Producto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public long? CategoriaId { get; set; }
    public string Unidad { get; set; } = string.Empty;
    public decimal PrecioLista { get; set; }
    public int TasaIva { get; set; }
    public bool Activo { get; set; }
    public List<CodigoProducto> Codigos { get; } = [];
}

public sealed class CodigoProducto
{
    public long Id { get; set; }
    public long ProductoId { get; set; }
    public string Valor { get; set; } = string.Empty;
}

public sealed class Categoria
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}

public sealed class Cliente
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefono { get; set; }
    public string? DireccionReferencia { get; set; }
    public string? CorreoElectronico { get; set; }
    public bool Activo { get; set; }
}

public sealed class Proveedor
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefono { get; set; }
    public bool Activo { get; set; }
}

public sealed class UbicacionStock
{
    public long Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}

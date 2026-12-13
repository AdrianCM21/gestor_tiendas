namespace GestionTiendas.Contratos.Acceso;

public static class RolesAcceso
{
    public const string Gerente = "gerente";
    public const string Vendedor = "vendedor";
}

public static class Permisos
{
    public const string VentasCrear = "ventas.crear";
    public const string CreditosCobrar = "creditos.cobrar";
    public const string StockConsultar = "stock.consultar";
    public const string ClientesConsultar = "clientes.consultar";
    public const string ClientesGestionar = "clientes.gestionar";
    public const string CatalogoGestionar = "catalogo.gestionar";
    public const string CajaOperar = "caja.operar";

    public const string EmpleadosGestionar = "empleados.gestionar";
    public const string PreciosModificar = "precios.modificar";
    public const string VentasAnular = "ventas.anular";
    public const string VentasDevolver = "ventas.devolver";
    public const string StockAjustar = "stock.ajustar";
    public const string ComprasRegistrar = "compras.registrar";
    public const string ReportesGerencia = "reportes.gerencia";
    public const string SalariosGestionar = "salarios.gestionar";

    public static readonly IReadOnlyList<string> Todos =
    [
        VentasCrear,
        CreditosCobrar,
        StockConsultar,
        ClientesConsultar,
        ClientesGestionar,
        CatalogoGestionar,
        CajaOperar,
        EmpleadosGestionar,
        PreciosModificar,
        VentasAnular,
        VentasDevolver,
        StockAjustar,
        ComprasRegistrar,
        ReportesGerencia,
        SalariosGestionar
    ];

    public static readonly IReadOnlyList<string> Vendedor =
    [
        VentasCrear,
        CreditosCobrar,
        StockConsultar,
        ClientesConsultar,
        ClientesGestionar,
        CajaOperar
    ];

    public static IReadOnlyList<string> ObtenerPorRol(string? codigoRol) =>
        codigoRol?.Trim().ToLowerInvariant() switch
        {
            RolesAcceso.Gerente => Todos,
            RolesAcceso.Vendedor => Vendedor,
            _ => []
        };
}


using System.Security.Cryptography;
using System.Text.Json;
using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Contratos.Ventas;
using GestionTiendas.Servicio.Helpers;
using GestionTiendas.Servicio.Modulos.Catalogo;
using Microsoft.AspNetCore.DataProtection;

namespace GestionTiendas.Servicio.Modulos.Ventas;

internal sealed class ServicioCarrito(ServicioCatalogo catalogo, IDataProtectionProvider proteccion, IConfiguration configuracion)
{
    private const int LimiteLineas = 200;
    private const decimal CantidadMaxima = 999_999_999_999_999.999m;
    private const decimal ImporteMaximo = 999_999_999_999_999_999m;
    private readonly IDataProtector protector = proteccion.CreateProtector("GestionTiendas.Ventas.PrecioCarrito.v1");

    internal async Task<ResultadoOperacion<PrecioEnCarrito>> CotizarAsync(SolicitudPrecioCarrito solicitud,
        string sesionId, CancellationToken ct)
    {
        if (solicitud.CarritoId == Guid.Empty)
            return ResultadoOperacion<PrecioEnCarrito>.Fallo(400, "Identificá el carrito antes de agregar un producto.");

        var producto = await catalogo.ObtenerProductoParaVentaAsync(solicitud.ProductoId, ct);
        if (producto is null)
            return ResultadoOperacion<PrecioEnCarrito>.Fallo(404, "El producto no existe o está inactivo.");

        var precio = new PrecioFijado(solicitud.CarritoId, sesionId, producto.Id, producto.Nombre, producto.Unidad,
            producto.PrecioLista, producto.TasaIva);
        return ResultadoOperacion<PrecioEnCarrito>.Ok(new PrecioEnCarrito(precio.ProductoId, precio.Nombre, precio.Unidad,
            precio.PrecioUnitario, precio.TasaIva, protector.Protect(JsonSerializer.Serialize(precio))));
    }

    internal ResultadoOperacion<CarritoCalculado> Calcular(SolicitudCalculoCarrito solicitud, string sesionId, bool gerente)
    {
        if (solicitud.CarritoId == Guid.Empty || solicitud.Lineas is null || solicitud.Lineas.Count > LimiteLineas
            || !DescuentoValido(solicitud.DescuentoPorcentaje))
            return ResultadoOperacion<CarritoCalculado>.Fallo(400, "Revisá el carrito y el descuento general.");

        var tope = Math.Clamp(configuracion.GetValue("Ventas:TopeDescuentoVendedor", 10m), 0, 100);
        var requiereAutorizacion = !gerente && solicitud.DescuentoPorcentaje > tope;
        var lineas = new List<LineaCalculada>(solicitud.Lineas.Count);
        var productos = new HashSet<long>();
        decimal subtotal = 0, descuento = 0, iva = 0;

        foreach (var linea in solicitud.Lineas)
        {
            if (linea is null || !DescuentoValido(linea.DescuentoPorcentaje))
                return ResultadoOperacion<CarritoCalculado>.Fallo(400, "Revisá el descuento de cada línea.");
            if (linea.DescuentoPorcentaje > 0 && solicitud.DescuentoPorcentaje > 0)
                return ResultadoOperacion<CarritoCalculado>.Fallo(400, "Aplicá el descuento por línea o sobre el total.");

            var precio = LeerPrecio(linea.PrecioProtegido);
            if (precio is null || precio.CarritoId != solicitud.CarritoId || precio.SesionId != sesionId)
                return ResultadoOperacion<CarritoCalculado>.Fallo(400, "El precio no pertenece a este carrito. Volvé a agregar el producto.");
            if (!productos.Add(precio.ProductoId))
                return ResultadoOperacion<CarritoCalculado>.Fallo(400, "Usá una sola línea por producto.");
            if (linea.Cantidad > CantidadMaxima || !UnidadesCatalogo.AdmiteCantidad(precio.Unidad, linea.Cantidad))
                return ResultadoOperacion<CarritoCalculado>.Fallo(400, $"Revisá la cantidad de {precio.Nombre}.");
            if (precio.PrecioUnitario > 0 && (ImporteMaximo - subtotal) / precio.PrecioUnitario < linea.Cantidad)
                return ResultadoOperacion<CarritoCalculado>.Fallo(400, "El importe del carrito supera el máximo admitido.");

            var baseLinea = precio.PrecioUnitario * linea.Cantidad;
            var porcentaje = linea.DescuentoPorcentaje + solicitud.DescuentoPorcentaje;
            var descuentoLinea = baseLinea * porcentaje / 100m;
            var importe = baseLinea - descuentoLinea;
            subtotal += baseLinea;
            descuento += descuentoLinea;
            var ivaLinea = importe * precio.TasaIva / (100 + precio.TasaIva);
            iva += ivaLinea;
            requiereAutorizacion |= !gerente && linea.DescuentoPorcentaje > tope;
            lineas.Add(new LineaCalculada(precio.ProductoId, precio.Nombre, precio.Unidad, precio.PrecioUnitario,
                precio.TasaIva, linea.Cantidad, importe, descuentoLinea, ivaLinea));
        }

        var sinRedondear = subtotal - descuento;
        var total = Redondear(sinRedondear);
        return ResultadoOperacion<CarritoCalculado>.Ok(new CarritoCalculado(lineas, subtotal, descuento, Redondear(iva),
            total - sinRedondear, total, tope, requiereAutorizacion));
    }

    private PrecioFijado? LeerPrecio(string? protegido)
    {
        if (string.IsNullOrWhiteSpace(protegido) || protegido.Length > 4096)
            return null;
        try
        {
            return JsonSerializer.Deserialize<PrecioFijado>(protector.Unprotect(protegido));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    private static bool DescuentoValido(decimal valor) => valor is >= 0 and <= 100 && Math.Round(valor, 2) == valor;

    private static decimal Redondear(decimal monto) => Math.Round(monto, 0, MidpointRounding.AwayFromZero);

    private sealed record PrecioFijado(Guid CarritoId, string SesionId, long ProductoId, string Nombre, string Unidad,
        decimal PrecioUnitario, int TasaIva);
}

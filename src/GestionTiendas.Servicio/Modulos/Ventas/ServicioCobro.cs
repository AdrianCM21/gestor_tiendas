using System.Security.Cryptography;
using System.Text.Json;
using GestionTiendas.Contratos.Acceso;
using GestionTiendas.Contratos.Ventas;
using GestionTiendas.Servicio.Helpers;
using GestionTiendas.Servicio.Infraestructura;
using GestionTiendas.Servicio.Modulos.Acceso;
using GestionTiendas.Servicio.Modulos.Stock;
using Microsoft.EntityFrameworkCore;

namespace GestionTiendas.Servicio.Modulos.Ventas;

internal sealed class ServicioCobro(NegocioDbContext db, ServicioCarrito carrito, ServicioStock stock, ServicioAcceso acceso,
    TimeProvider reloj)
{
    private const decimal PagoMaximo = 999_999_999_999_999_999m;

    internal async Task<ResultadoOperacion<TerminalVentas>> ObtenerTerminalAsync(Guid id, CancellationToken ct)
    {
        var terminal = await db.Set<TerminalVenta>().AsNoTracking().Where(t => t.Id == id)
            .Select(t => new TerminalVentas(t.Id, t.UbicacionId, t.Ubicacion.Nombre, t.Ubicacion.Codigo, t.Ubicacion.Activo))
            .SingleOrDefaultAsync(ct);
        return terminal is null ? ResultadoOperacion<TerminalVentas>.Fallo(404, "Configurá la ubicación de esta terminal.")
            : ResultadoOperacion<TerminalVentas>.Ok(terminal);
    }

    internal async Task<ResultadoOperacion<TerminalVentas>> AsignarTerminalAsync(Guid id, AsignarTerminal solicitud, CancellationToken ct)
    {
        if (id == Guid.Empty || !await db.UbicacionesStock.AnyAsync(u => u.Id == solicitud.UbicacionId && u.Activo, ct))
            return ResultadoOperacion<TerminalVentas>.Fallo(400, "Seleccioná una ubicación activa para la terminal.");

        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO terminal_venta (id, ubicacion_id) VALUES ({id}, {solicitud.UbicacionId})
            ON CONFLICT (id) DO UPDATE SET ubicacion_id = EXCLUDED.ubicacion_id
            """, ct);
        return await ObtenerTerminalAsync(id, ct);
    }

    internal async Task<IReadOnlyList<VentaConfirmada>> HistorialAsync(Guid terminalId, int usuarioId, bool gerente,
        int? pagina, CancellationToken ct)
    {
        var desplazamiento = (Math.Clamp(pagina ?? 1, 1, int.MaxValue / 50) - 1) * 50;
        var ventas = await Ventas().Where(v => v.TerminalId == terminalId && (gerente || v.RegistradaPorId == usuarioId))
            .OrderByDescending(v => v.Id).Skip(desplazamiento).Take(50).ToListAsync(ct);
        return ventas.Select(Ficha).ToArray();
    }

    internal async Task<ResultadoOperacion<VentaConfirmada>> ConfirmarAsync(SolicitudConfirmarVenta solicitud, string sesion,
        int usuarioId, int empleadoId, string operador, bool gerente, CancellationToken ct)
    {
        if (solicitud.OperacionId == Guid.Empty || solicitud.TerminalId == Guid.Empty || solicitud.Carrito?.Lineas is not { Count: > 0 })
            return ResultadoOperacion<VentaConfirmada>.Fallo(400, "Completá la terminal y agregá productos antes de cobrar.");

        // La huella excluye la contraseña para recuperar un cobro confirmado sin volver a pedirla.
        var huella = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            solicitud.TerminalId, solicitud.Carrito, solicitud.Medio, solicitud.Recibido
        })));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({solicitud.OperacionId.ToString("D")}, 404))
            """, ct);
        var confirmada = await Ventas().SingleOrDefaultAsync(v => v.OperacionId == solicitud.OperacionId, ct);
        if (confirmada is not null)
            return confirmada.RegistradaPorId == usuarioId && confirmada.HuellaSolicitud == huella
                ? ResultadoOperacion<VentaConfirmada>.Ok(Ficha(confirmada))
                : ResultadoOperacion<VentaConfirmada>.Fallo(409, "La operación ya se usó con otros datos.");

        var terminal = (await db.Set<TerminalVenta>().FromSql($"""
            SELECT * FROM terminal_venta WHERE id = {solicitud.TerminalId} FOR SHARE
            """).AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (terminal is null)
            return ResultadoOperacion<VentaConfirmada>.Fallo(409, "Configurá la ubicación de esta terminal.");

        var calculo = carrito.Calcular(solicitud.Carrito, sesion, gerente);
        if (calculo.Datos is not { } total)
            return ResultadoOperacion<VentaConfirmada>.Fallo(calculo.CodigoHttp, calculo.Error!);

        var efectivo = solicitud.Medio == MediosContado.Efectivo;
        if (efectivo)
        {
            if (solicitud.Recibido is not { } monto || monto < total.Total || monto > PagoMaximo || decimal.Truncate(monto) != monto)
                return ResultadoOperacion<VentaConfirmada>.Fallo(400, "Ingresá en guaraníes enteros el efectivo recibido, por lo menos el total.");
        }
        else if (solicitud.Medio is not (MediosContado.Transferencia or MediosContado.Billetera) || solicitud.Recibido is not null)
        {
            return ResultadoOperacion<VentaConfirmada>.Fallo(400, "Seleccioná efectivo, transferencia o billetera.");
        }

        Usuario? autorizante = null;
        if (solicitud.Autorizacion is { } credenciales)
        {
            autorizante = await acceso.VerificarCredencialesAsync(credenciales.NombreUsuario, credenciales.Contrasena, ct);
            if (autorizante?.Rol.Codigo != RolesAcceso.Gerente)
                return ResultadoOperacion<VentaConfirmada>.Fallo(403, "Ingresá credenciales válidas de un Gerente activo.");
        }
        if (total.RequiereAutorizacionDescuento && autorizante is null)
            return ResultadoOperacion<VentaConfirmada>.Fallo(422, "El descuento requiere autorización del Gerente.");

        var venta = new Venta
        {
            OperacionId = solicitud.OperacionId, HuellaSolicitud = huella, TerminalId = terminal.Id, UbicacionId = terminal.UbicacionId,
            RegistradaPorId = usuarioId, VendedorId = empleadoId, Operador = operador, Fecha = reloj.GetUtcNow(),
            Subtotal = total.Subtotal, Descuento = total.Descuento, Iva = total.Iva, AjusteRedondeo = total.AjusteRedondeo, Total = total.Total,
            Pago = new PagoVenta { Medio = solicitud.Medio, Recibido = solicitud.Recibido, Importe = total.Total },
            Lineas = total.Lineas.Select(l => new VentaDetalle
            {
                ProductoId = l.ProductoId, Producto = l.Nombre, Unidad = l.Unidad, TasaIva = l.TasaIva,
                Cantidad = l.Cantidad, PrecioUnitario = l.PrecioUnitario, Descuento = l.Descuento,
                Iva = decimal.Round(l.Iva, 10), Importe = l.Importe
            }).ToList()
        };
        db.Add(venta);
        var salida = await stock.RegistrarSalidaVentaAsync(venta, autorizante is not null, ct);
        if (salida.CodigoHttp != 200)
            return ResultadoOperacion<VentaConfirmada>.Fallo(salida.CodigoHttp, salida.Error!);

        venta.UbicacionNombre = (await db.UbicacionesStock.FindAsync([venta.UbicacionId], ct))!.Nombre;
        venta.AutorizoStockNegativo = salida.Datos;
        venta.AutorizoDescuento = total.RequiereAutorizacionDescuento;
        if (venta.AutorizoStockNegativo || venta.AutorizoDescuento)
        {
            venta.AutorizadaPorId = autorizante?.Id;
            venta.AutorizadaPor = autorizante?.NombreUsuario;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ResultadoOperacion<VentaConfirmada>.Creado(Ficha(venta));
    }

    private IQueryable<Venta> Ventas() => db.Set<Venta>().AsNoTracking().Include(v => v.Lineas).Include(v => v.Pago);

    private static VentaConfirmada Ficha(Venta v) => new(v.Id, v.Fecha, v.UbicacionNombre, v.Operador,
        v.Pago.Medio, v.Pago.Recibido, v.Pago.Recibido is { } monto ? monto - v.Pago.Importe : 0, v.Subtotal,
        v.Descuento, v.Iva, v.AjusteRedondeo, v.Total, v.AutorizadaPor, v.AutorizoStockNegativo, v.AutorizoDescuento,
        v.Lineas.OrderBy(l => l.Id).Select(l => new DetalleVentaConfirmada(l.Producto, l.Unidad, l.Cantidad,
            l.PrecioUnitario, l.TasaIva, l.Descuento, l.Iva, l.Importe)).ToArray());
}

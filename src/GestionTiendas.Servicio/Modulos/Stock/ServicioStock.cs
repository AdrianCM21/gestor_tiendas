using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Contratos.Stock;
using GestionTiendas.Servicio.Modulos.Catalogo;
using GestionTiendas.Servicio.Modulos.Ventas;
using GestionTiendas.Servicio.Helpers;
using GestionTiendas.Servicio.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GestionTiendas.Servicio.Modulos.Stock;

internal sealed class ServicioStock(NegocioDbContext db, TimeProvider reloj)
{
    private const decimal Maximo = 999_999_999_999_999.999m;

    internal Task<List<FichaUbicacion>> UbicacionesAsync(CancellationToken ct) =>
        db.UbicacionesStock.OrderBy(u => u.Nombre)
            .Select(u => new FichaUbicacion(u.Id, u.Codigo, u.Nombre, u.Activo)).ToListAsync(ct);

    internal Task<List<SaldoStock>> ExistenciasAsync(long? ubicacionId, CancellationToken ct) =>
        db.Set<Existencia>().Where(e => ubicacionId == null || e.UbicacionId == ubicacionId)
            .OrderBy(e => e.Ubicacion.Nombre).ThenBy(e => e.Producto.Nombre).ThenBy(e => e.ProductoId)
            .Select(e => new SaldoStock(e.ProductoId, e.Producto.Nombre, e.UbicacionId, e.Ubicacion.Nombre,
                e.Producto.Unidad, e.CantidadActual)).ToListAsync(ct);

    internal Task<List<MovimientoInventario>> MovimientosAsync(long? ubicacionId, int? pagina, CancellationToken ct) =>
        db.Set<MovimientoStock>().Where(m => ubicacionId == null || m.UbicacionId == ubicacionId)
            .OrderByDescending(m => m.Id).Skip((Math.Clamp(pagina ?? 1, 1, RutasStock.UltimaPagina) - 1) * RutasStock.TamanoPagina).Take(RutasStock.TamanoPagina)
            .Select(m => new MovimientoInventario(m.Id, m.Existencia.Producto.Nombre, m.Existencia.Ubicacion.Nombre,
                m.Existencia.Producto.Unidad, m.CantidadDelta, m.OcurridoEn,
                m.VentaDetalle != null ? "Venta" : m.RecepcionDetalle != null ? "Recepción" : "Ajuste",
                m.VentaDetalle != null ? m.VentaDetalle.VentaId
                    : m.RecepcionDetalle != null ? m.RecepcionDetalle.RecepcionId : m.AjusteDetalle!.AjusteId,
                m.VentaDetalle != null ? m.VentaDetalle.Producto
                    : m.RecepcionDetalle != null ? m.RecepcionDetalle.Recepcion.Proveedor.Nombre : m.AjusteDetalle!.Ajuste.Motivo,
                m.VentaDetalle != null ? m.VentaDetalle.Venta.Operador
                    : m.RecepcionDetalle != null ? m.RecepcionDetalle.Recepcion.RegistradaPor.NombreUsuario
                    : m.AjusteDetalle!.Ajuste.RegistradoPor.NombreUsuario)).ToListAsync(ct);

    private IQueryable<Recepcion> RecepcionesConDetalle() =>
        db.Set<Recepcion>().Include(r => r.Proveedor).Include(r => r.Ubicacion)
            .Include(r => r.Lineas).ThenInclude(l => l.Producto);

    internal async Task<List<RecepcionRegistrada>> RecepcionesAsync(long? ubicacionId, int? pagina, CancellationToken ct) =>
        (await RecepcionesConDetalle().AsNoTracking().Where(r => ubicacionId == null || r.UbicacionId == ubicacionId)
            .OrderByDescending(r => r.Id).Skip((Math.Clamp(pagina ?? 1, 1, RutasStock.UltimaPagina) - 1) * RutasStock.TamanoPagina).Take(RutasStock.TamanoPagina).ToListAsync(ct)).Select(Ficha).ToList();

    internal async Task<ResultadoOperacion<RecepcionRegistrada>> RecibirAsync(SolicitudRecepcion solicitud, int usuarioId, CancellationToken ct)
    {
        var documento = solicitud.DocumentoProveedor?.Trim();
        if (documento == "") documento = null;
        var lineas = solicitud.Lineas?.Where(l => l is not null).OrderBy(l => l.ProductoId).ToArray() ?? [];
        if (solicitud.OperacionId == Guid.Empty || documento?.Length > 80 || lineas.Length != solicitud.Lineas?.Count
            || !LineasValidas(lineas.Select(l => l.ProductoId))
            || lineas.Any(l => l.Cantidad <= 0 || l.Cantidad > Maximo || l.CostoUnitario is < 0 or > Maximo
                || decimal.Round(l.CostoUnitario, 3) != l.CostoUnitario))
            return ResultadoOperacion<RecepcionRegistrada>.Fallo(400, "Revisá los productos, cantidades y costos de la recepción.");

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ubicacion = await BloquearUbicacionAsync(solicitud.UbicacionId, ct);
        var anterior = await RecepcionesConDetalle().SingleOrDefaultAsync(r => r.OperacionId == solicitud.OperacionId, ct);
        if (anterior is not null)
            return anterior.RegistradaPorId == usuarioId && anterior.UbicacionId == solicitud.UbicacionId
                && anterior.ProveedorId == solicitud.ProveedorId && anterior.DocumentoProveedor == documento
                && anterior.Lineas.OrderBy(l => l.ProductoId)
                    .Select(l => new LineaRecepcion(l.ProductoId, l.Cantidad, l.CostoUnitario)).SequenceEqual(lineas)
                ? ResultadoOperacion<RecepcionRegistrada>.Ok(Ficha(anterior))
                : ResultadoOperacion<RecepcionRegistrada>.Fallo(409, "La operación ya corresponde a otra recepción.");

        var proveedor = await db.Proveedores.FindAsync([solicitud.ProveedorId], ct);
        if (ubicacion?.Activo != true || proveedor?.Activo != true)
            return ResultadoOperacion<RecepcionRegistrada>.Fallo(400, "Elegí una ubicación y un proveedor activos.");

        var movimientos = lineas.Select(l => (l.ProductoId, Delta: l.Cantidad)).ToArray();
        var (saldos, codigo, error) = await ActualizarExistenciasAsync(ubicacion.Id, movimientos, ct);
        if (saldos is null)
            return ResultadoOperacion<RecepcionRegistrada>.Fallo(codigo, error!);

        var recepcion = new Recepcion
        {
            OperacionId = solicitud.OperacionId, Ubicacion = ubicacion, Proveedor = proveedor,
            RegistradaPorId = usuarioId, Fecha = reloj.GetUtcNow(), DocumentoProveedor = documento
        };
        db.Add(recepcion);
        foreach (var linea in lineas)
        {
            var saldo = saldos[linea.ProductoId];
            var detalle = new RecepcionDetalle
            {
                Recepcion = recepcion, Producto = saldo.Producto, Cantidad = linea.Cantidad, CostoUnitario = linea.CostoUnitario
            };
            db.Add(new MovimientoStock
            {
                Existencia = saldo, RecepcionDetalle = detalle, CantidadDelta = linea.Cantidad, OcurridoEn = recepcion.Fecha
            });
        }
        if (!await GuardarAsync("uq_recepcion_operacion_id", ct))
            return ResultadoOperacion<RecepcionRegistrada>.Fallo(409, "La operación ya corresponde a otra recepción.");
        await transaccion.CommitAsync(ct);
        return ResultadoOperacion<RecepcionRegistrada>.Creado(Ficha(recepcion));
    }

    internal async Task<ResultadoOperacion<AjusteRegistrado>> AjustarAsync(SolicitudAjuste solicitud, int usuarioId, CancellationToken ct)
    {
        var motivo = solicitud.Motivo?.Trim() ?? "";
        var lineas = solicitud.Lineas?.Where(l => l is not null).OrderBy(l => l.ProductoId).ToArray() ?? [];
        if (solicitud.OperacionId == Guid.Empty || motivo.Length is 0 or > 240 || lineas.Length != solicitud.Lineas?.Count
            || !LineasValidas(lineas.Select(l => l.ProductoId)) || lineas.Any(l => l.CantidadDelta is 0 or < -Maximo or > Maximo))
            return ResultadoOperacion<AjusteRegistrado>.Fallo(400, "Ingresá el motivo del ajuste y revisá las cantidades.");

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ubicacion = await BloquearUbicacionAsync(solicitud.UbicacionId, ct);
        var anterior = await db.Set<AjusteStock>().Include(a => a.Lineas)
            .SingleOrDefaultAsync(a => a.OperacionId == solicitud.OperacionId, ct);
        if (anterior is not null)
            return anterior.RegistradoPorId == usuarioId && anterior.UbicacionId == solicitud.UbicacionId && anterior.Motivo == motivo
                && anterior.Lineas.OrderBy(l => l.ProductoId).Select(l => new LineaAjuste(l.ProductoId, l.CantidadDelta)).SequenceEqual(lineas)
                ? ResultadoOperacion<AjusteRegistrado>.Ok(new AjusteRegistrado(anterior.Id))
                : ResultadoOperacion<AjusteRegistrado>.Fallo(409, "La operación ya corresponde a otro ajuste.");

        if (ubicacion?.Activo != true)
            return ResultadoOperacion<AjusteRegistrado>.Fallo(400, "Elegí una ubicación activa.");
        var movimientos = lineas.Select(l => (l.ProductoId, Delta: l.CantidadDelta)).ToArray();
        var (saldos, codigo, error) = await ActualizarExistenciasAsync(ubicacion.Id, movimientos, ct);
        if (saldos is null)
            return ResultadoOperacion<AjusteRegistrado>.Fallo(codigo, error!);

        var ajuste = new AjusteStock { OperacionId = solicitud.OperacionId, Ubicacion = ubicacion,
            RegistradoPorId = usuarioId, Fecha = reloj.GetUtcNow(), Motivo = motivo };
        db.Add(ajuste);
        foreach (var linea in lineas)
        {
            var saldo = saldos[linea.ProductoId];
            var detalle = new AjusteDetalle { Ajuste = ajuste, Producto = saldo.Producto, CantidadDelta = linea.CantidadDelta };
            db.Add(new MovimientoStock
            {
                Existencia = saldo, AjusteDetalle = detalle, CantidadDelta = linea.CantidadDelta, OcurridoEn = ajuste.Fecha
            });
        }
        if (!await GuardarAsync("uq_ajuste_stock_operacion_id", ct))
            return ResultadoOperacion<AjusteRegistrado>.Fallo(409, "La operación ya corresponde a otro ajuste.");
        await transaccion.CommitAsync(ct);
        return ResultadoOperacion<AjusteRegistrado>.Creado(new AjusteRegistrado(ajuste.Id));
    }

    internal async Task<ResultadoOperacion<bool>> RegistrarSalidaVentaAsync(Venta venta, bool autorizarNegativo, CancellationToken ct)
    {
        var ubicacion = await BloquearUbicacionAsync(venta.UbicacionId, ct);
        if (ubicacion?.Activo != true)
            return ResultadoOperacion<bool>.Fallo(409, "La ubicación de la terminal está inactiva.");

        var movimientos = venta.Lineas.Select(l => (l.ProductoId, Delta: -l.Cantidad)).ToArray();
        var (saldos, codigo, error) = await ActualizarExistenciasAsync(ubicacion.Id, movimientos, ct, esVenta: true, autorizarNegativo);
        if (saldos is null)
            return ResultadoOperacion<bool>.Fallo(codigo, error!);

        foreach (var linea in venta.Lineas)
        {
            var saldo = saldos[linea.ProductoId];
            if (saldo.Producto.Unidad != linea.Unidad)
                return ResultadoOperacion<bool>.Fallo(409, $"Cambió la unidad de {linea.Producto}. Quitá la línea y volvé a agregarla.");
            db.Add(new MovimientoStock
            {
                Existencia = saldo, VentaDetalle = linea, CantidadDelta = -linea.Cantidad, OcurridoEn = venta.Fecha
            });
        }
        return ResultadoOperacion<bool>.Ok(saldos.Values.Any(s => s.CantidadActual < 0));
    }

    // Una ubicación serializa sus escrituras, incluso cuando todavía no existe un saldo.
    private async Task<UbicacionStock?> BloquearUbicacionAsync(long ubicacionId, CancellationToken ct) =>
        (await db.UbicacionesStock.FromSql($"""
            SELECT * FROM ubicacion_stock WHERE id = {ubicacionId} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();

    private async Task<(Dictionary<long, Existencia>? Saldos, int Codigo, string? Error)> ActualizarExistenciasAsync(
        long ubicacionId, (long ProductoId, decimal Delta)[] movimientos, CancellationToken ct,
        bool esVenta = false, bool autorizarNegativo = false)
    {
        var ids = movimientos.Select(m => m.ProductoId).ToArray();
        var productos = (await db.Productos.FromSql($"""
            SELECT * FROM producto WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE
            """).ToListAsync(ct)).ToDictionary(p => p.Id);
        var saldos = await db.Set<Existencia>().Where(e => e.UbicacionId == ubicacionId && ids.Contains(e.ProductoId))
            .ToDictionaryAsync(e => e.ProductoId, ct);
        foreach (var (productoId, delta) in movimientos)
        {
            if (!productos.TryGetValue(productoId, out var producto) || !producto.Activo)
                return (null, 400, "Uno de los productos no existe o está inactivo.");
            if (!UnidadesCatalogo.AdmiteCantidad(producto.Unidad, Math.Abs(delta)))
                return (null, 400, $"La cantidad de {producto.Nombre} no respeta su unidad de medida.");

            if (!saldos.TryGetValue(productoId, out var saldo))
            {
                saldo = new Existencia { ProductoId = productoId, UbicacionId = ubicacionId, Producto = producto };
                saldos.Add(productoId, saldo);
                db.Add(saldo);
            }
            var nuevaCantidad = saldo.CantidadActual + delta;
            if (nuevaCantidad < 0 && esVenta && !autorizarNegativo)
                return (null, 422, $"No hay stock suficiente de {producto.Nombre}. Se requiere autorización del Gerente.");
            if (nuevaCantidad is < -Maximo or > Maximo || (nuevaCantidad < 0 && !autorizarNegativo))
                return (null, 409, $"La operación dejaría un saldo fuera de rango para {producto.Nombre}.");
            saldo.CantidadActual = nuevaCantidad;
            saldo.ActualizadaEn = reloj.GetUtcNow();
        }
        return (saldos, 0, null);
    }

    private async Task<bool> GuardarAsync(string indice, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException p
            && p.SqlState == PostgresErrorCodes.UniqueViolation && p.ConstraintName == indice)
        {
            return false;
        }
    }

    private static bool LineasValidas(IEnumerable<long> ids)
    {
        var productos = ids.ToArray();
        return productos.Length is > 0 and <= 200 && productos.Distinct().Count() == productos.Length;
    }

    private static RecepcionRegistrada Ficha(Recepcion r) =>
        new(r.Id, r.ProveedorId, r.Proveedor.Nombre, r.UbicacionId, r.Ubicacion.Nombre, r.DocumentoProveedor, r.Fecha,
            r.Lineas.OrderBy(l => l.Id).Select(l =>
                new DetalleRecepcion(l.ProductoId, l.Producto.Nombre, l.Producto.Unidad, l.Cantidad, l.CostoUnitario)).ToList());
}

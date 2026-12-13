using System.Net.Mail;
using GestionTiendas.Contratos.Catalogo;
using GestionTiendas.Servicio.Helpers;
using GestionTiendas.Servicio.Infraestructura;
using GestionTiendas.Servicio.Modulos.Stock;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GestionTiendas.Servicio.Modulos.Catalogo;

internal sealed class ServicioCatalogo(NegocioDbContext db)
{
    private const decimal PrecioMaximo = 999_999_999_999_999_999m;

    public async Task<IReadOnlyList<FichaProducto>> ListarProductosAsync(string? busqueda, CancellationToken ct)
    {
        var texto = busqueda?.Trim() ?? string.Empty;
        var nombre = texto.ToLowerInvariant();
        var productos = await db.Productos.AsNoTracking().Include(x => x.Codigos)
            .Where(x => texto == "" || x.Nombre.ToLower().Contains(nombre) || x.Codigos.Any(c => c.Valor == texto))
            .OrderBy(x => x.Nombre).ThenBy(x => x.Id).ToListAsync(ct);
        return productos.Select(Ficha).ToList();
    }

    internal Task<Producto?> ObtenerProductoParaVentaAsync(long id, CancellationToken ct) =>
        db.Productos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.Activo, ct);

    public async Task<ResultadoOperacion<FichaProducto>> BuscarCodigoAsync(string codigo, CancellationToken ct)
    {
        var valor = codigo.Trim();
        if (valor.Length is 0 or > 256)
            return ResultadoOperacion<FichaProducto>.Fallo(400, "Ingresá un código válido.");

        var producto = await db.Productos.AsNoTracking().Include(x => x.Codigos)
            .SingleOrDefaultAsync(x => x.Codigos.Any(c => c.Valor == valor), ct);
        return producto is null
            ? ResultadoOperacion<FichaProducto>.Fallo(404, "No se encontró un producto con ese código.")
            : ResultadoOperacion<FichaProducto>.Ok(Ficha(producto));
    }

    public async Task<ResultadoOperacion<FichaProducto>> GuardarProductoAsync(
        long? id, SolicitudProducto solicitud, CancellationToken ct)
    {
        var nombre = CampoOpcional(solicitud.Nombre);
        var codigos = solicitud.Codigos?.Select(c => c?.Trim() ?? "").ToArray() ?? [];
        if (nombre is null || nombre.Length > 120)
            return ResultadoOperacion<FichaProducto>.Fallo(400, "Ingresá el nombre del producto (hasta 120 caracteres).");
        if (codigos.Length == 0 || codigos.Any(x => x.Length is 0 or > 256))
            return ResultadoOperacion<FichaProducto>.Fallo(400, "Ingresá al menos un código válido de hasta 256 caracteres.");
        if (codigos.Distinct(StringComparer.Ordinal).Count() != codigos.Length)
            return ResultadoOperacion<FichaProducto>.Fallo(409, "La ficha contiene un código repetido.");
        if (!UnidadesCatalogo.EsValida(solicitud.Unidad))
            return ResultadoOperacion<FichaProducto>.Fallo(400, "Elegí una unidad de medida válida.");
        if (solicitud.PrecioLista is < 0 or > PrecioMaximo || decimal.Truncate(solicitud.PrecioLista) != solicitud.PrecioLista)
            return ResultadoOperacion<FichaProducto>.Fallo(400, "Ingresá un precio en guaraníes enteros, desde cero.");
        if (solicitud.TasaIva is not (0 or 5 or 10))
            return ResultadoOperacion<FichaProducto>.Fallo(400, "Elegí IVA 10 %, 5 % o exento.");

        await using var transaccion = id is not null ? await db.Database.BeginTransactionAsync(ct) : null;
        var producto = id is null
            ? new Producto()
            : (await db.Productos.FromSql($"SELECT * FROM producto WHERE id = {id.Value} FOR UPDATE").ToListAsync(ct))
                .SingleOrDefault();
        if (producto is null)
            return ResultadoOperacion<FichaProducto>.Fallo(404, "No se encontró el producto.");
        if (solicitud.CategoriaId is long categoriaId && !await db.Categorias.AnyAsync(x => x.Id == categoriaId, ct))
            return ResultadoOperacion<FichaProducto>.Fallo(400, "La categoría seleccionada no existe.");

        if (id is not null)
        {
            if (producto.Unidad != solicitud.Unidad && await db.Set<Existencia>().AnyAsync(e => e.ProductoId == producto.Id, ct))
                return ResultadoOperacion<FichaProducto>.Fallo(409, "El producto ya tiene historial de stock. Conservá su unidad de medida.");
            await db.Entry(producto).Collection(p => p.Codigos).LoadAsync(ct);
        }

        producto.Nombre = nombre;
        producto.CategoriaId = solicitud.CategoriaId;
        producto.Unidad = solicitud.Unidad;
        producto.PrecioLista = solicitud.PrecioLista;
        producto.TasaIva = solicitud.TasaIva;
        producto.Activo = solicitud.Activo;
        producto.Codigos.RemoveAll(x => !codigos.Contains(x.Valor, StringComparer.Ordinal));
        foreach (var codigo in codigos)
        {
            if (!producto.Codigos.Any(x => x.Valor == codigo))
                producto.Codigos.Add(new CodigoProducto { Valor = codigo });
        }
        if (id is null)
            db.Productos.Add(producto);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: MapeoCatalogo.IndiceCodigoProducto })
        {
            return ResultadoOperacion<FichaProducto>.Fallo(409, "Uno de los códigos ya pertenece a otro producto.");
        }
        if (transaccion is not null)
            await transaccion.CommitAsync(ct);
        return ResultadoGuardar(id, Ficha(producto));
    }

    public async Task<IReadOnlyList<FichaCategoria>> ListarCategoriasAsync(string? busqueda, CancellationToken ct)
    {
        var texto = busqueda?.Trim().ToLowerInvariant() ?? "";
        return await db.Categorias.AsNoTracking().Where(x => texto == "" || x.Nombre.ToLower().Contains(texto))
            .OrderBy(x => x.Nombre).ThenBy(x => x.Id).Select(x => new FichaCategoria(x.Id, x.Nombre, x.Activo))
            .ToListAsync(ct);
    }

    public async Task<ResultadoOperacion<FichaCategoria>> GuardarCategoriaAsync(
        long? id, SolicitudCategoria solicitud, CancellationToken ct)
    {
        var nombre = CampoOpcional(solicitud.Nombre);
        if (nombre is null || nombre.Length > 120)
            return ResultadoOperacion<FichaCategoria>.Fallo(400, "Ingresá el nombre de la categoría (hasta 120 caracteres).");
        var categoria = id is null ? new Categoria() : await db.Categorias.FindAsync([id.Value], ct);
        if (categoria is null)
            return ResultadoOperacion<FichaCategoria>.Fallo(404, "No se encontró la categoría.");
        categoria.Nombre = nombre;
        categoria.Activo = solicitud.Activo;
        if (id is null)
            db.Categorias.Add(categoria);
        await db.SaveChangesAsync(ct);
        return ResultadoGuardar(id, new FichaCategoria(categoria.Id, categoria.Nombre, categoria.Activo));
    }

    public async Task<IReadOnlyList<FichaCliente>> ListarClientesAsync(string? busqueda, CancellationToken ct)
    {
        var texto = busqueda?.Trim().ToLowerInvariant() ?? "";
        return await db.Clientes.AsNoTracking()
            .Where(x => texto == "" || x.Nombre.ToLower().Contains(texto)
                || (x.Telefono != null && x.Telefono.Contains(texto))
                || (x.Documento != null && x.Documento.ToLower().Contains(texto)))
            .OrderBy(x => x.Nombre).ThenBy(x => x.Id)
            .Select(x => new FichaCliente(x.Id, x.Nombre, x.Documento, x.Telefono,
                x.DireccionReferencia, x.CorreoElectronico, x.Activo))
            .ToListAsync(ct);
    }

    public async Task<ResultadoOperacion<FichaCliente>> GuardarClienteAsync(
        long? id, SolicitudCliente solicitud, CancellationToken ct)
    {
        var nombre = CampoOpcional(solicitud.Nombre);
        var documento = CampoOpcional(solicitud.Documento);
        var telefono = CampoOpcional(solicitud.Telefono);
        var direccion = CampoOpcional(solicitud.DireccionReferencia);
        var correo = CampoOpcional(solicitud.CorreoElectronico);
        if (nombre is null || nombre.Length > 120)
            return ResultadoOperacion<FichaCliente>.Fallo(400, "Ingresá el nombre del cliente (hasta 120 caracteres).");
        if (documento?.Length > 40 || telefono?.Length > 40 || direccion?.Length > 240)
            return ResultadoOperacion<FichaCliente>.Fallo(400, "El documento y el teléfono admiten hasta 40 caracteres y la referencia hasta 240.");
        if (correo is not null && (correo.Length > 254 || !MailAddress.TryCreate(correo, out var direccionCorreo)
            || direccionCorreo.Address != correo))
            return ResultadoOperacion<FichaCliente>.Fallo(400, "Ingresá un correo válido o dejá el campo vacío.");

        var cliente = id is null ? new Cliente() : await db.Clientes.FindAsync([id.Value], ct);
        if (cliente is null)
            return ResultadoOperacion<FichaCliente>.Fallo(404, "No se encontró el cliente.");
        cliente.Nombre = nombre;
        cliente.Documento = documento;
        cliente.Telefono = telefono;
        cliente.DireccionReferencia = direccion;
        cliente.CorreoElectronico = correo;
        cliente.Activo = solicitud.Activo;
        if (id is null)
            db.Clientes.Add(cliente);
        await db.SaveChangesAsync(ct);
        return ResultadoGuardar(id, new FichaCliente(cliente.Id, nombre, documento, telefono, direccion, correo, cliente.Activo));
    }

    public async Task<IReadOnlyList<FichaProveedor>> ListarProveedoresAsync(string? busqueda, CancellationToken ct)
    {
        var texto = busqueda?.Trim().ToLowerInvariant() ?? "";
        return await db.Proveedores.AsNoTracking()
            .Where(x => texto == "" || x.Nombre.ToLower().Contains(texto)
                || (x.Telefono != null && x.Telefono.Contains(texto))
                || (x.Documento != null && x.Documento.ToLower().Contains(texto)))
            .OrderBy(x => x.Nombre).ThenBy(x => x.Id)
            .Select(x => new FichaProveedor(x.Id, x.Nombre, x.Documento, x.Telefono, x.Activo)).ToListAsync(ct);
    }

    public async Task<ResultadoOperacion<FichaProveedor>> GuardarProveedorAsync(
        long? id, SolicitudProveedor solicitud, CancellationToken ct)
    {
        var nombre = CampoOpcional(solicitud.Nombre);
        var documento = CampoOpcional(solicitud.Documento);
        var telefono = CampoOpcional(solicitud.Telefono);
        if (nombre is null || nombre.Length > 120)
            return ResultadoOperacion<FichaProveedor>.Fallo(400, "Ingresá el nombre del proveedor (hasta 120 caracteres).");
        if (documento?.Length > 40 || telefono?.Length > 40)
            return ResultadoOperacion<FichaProveedor>.Fallo(400, "El documento y el teléfono admiten hasta 40 caracteres.");

        var proveedor = id is null ? new Proveedor() : await db.Proveedores.FindAsync([id.Value], ct);
        if (proveedor is null)
            return ResultadoOperacion<FichaProveedor>.Fallo(404, "No se encontró el proveedor.");
        proveedor.Nombre = nombre;
        proveedor.Documento = documento;
        proveedor.Telefono = telefono;
        proveedor.Activo = solicitud.Activo;
        if (id is null)
            db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync(ct);
        return ResultadoGuardar(id, new FichaProveedor(proveedor.Id, nombre, documento, telefono, proveedor.Activo));
    }

    public async Task<IReadOnlyList<FichaUbicacion>> ListarUbicacionesAsync(string? busqueda, CancellationToken ct)
    {
        var codigo = busqueda?.Trim() ?? "";
        var nombre = codigo.ToLowerInvariant();
        return await db.UbicacionesStock.AsNoTracking()
            .Where(x => codigo == "" || x.Codigo == codigo || x.Nombre.ToLower().Contains(nombre))
            .OrderBy(x => x.Nombre).ThenBy(x => x.Id)
            .Select(x => new FichaUbicacion(x.Id, x.Codigo, x.Nombre, x.Activo)).ToListAsync(ct);
    }

    public async Task<ResultadoOperacion<FichaUbicacion>> GuardarUbicacionAsync(
        long? id, SolicitudUbicacion solicitud, CancellationToken ct)
    {
        var nombre = CampoOpcional(solicitud.Nombre);
        var codigo = CampoOpcional(solicitud.Codigo);
        if (nombre is null || nombre.Length > 120 || codigo is null || codigo.Length > 40)
            return ResultadoOperacion<FichaUbicacion>.Fallo(400, "Ingresá un nombre de hasta 120 caracteres y un código de hasta 40.");

        var ubicacion = id is null ? new UbicacionStock() : await db.UbicacionesStock.FindAsync([id.Value], ct);
        if (ubicacion is null)
            return ResultadoOperacion<FichaUbicacion>.Fallo(404, "No se encontró la ubicación.");
        ubicacion.Codigo = codigo;
        ubicacion.Nombre = nombre;
        ubicacion.Activo = solicitud.Activo;
        if (id is null)
            db.UbicacionesStock.Add(ubicacion);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: MapeoCatalogo.IndiceCodigoUbicacion })
        {
            return ResultadoOperacion<FichaUbicacion>.Fallo(409, "Ya existe una ubicación con ese código.");
        }
        return ResultadoGuardar(id, new FichaUbicacion(ubicacion.Id, codigo, nombre, ubicacion.Activo));
    }

    private static FichaProducto Ficha(Producto producto) => new(
        producto.Id, producto.Nombre, producto.CategoriaId, producto.Unidad, producto.PrecioLista, producto.TasaIva,
        producto.Codigos.OrderBy(x => x.Id).Select(x => x.Valor).ToArray(), producto.Activo);

    private static string? CampoOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static ResultadoOperacion<T> ResultadoGuardar<T>(long? id, T ficha) =>
        id is null ? ResultadoOperacion<T>.Creado(ficha) : ResultadoOperacion<T>.Ok(ficha);
}

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class PedidosServicio(ReservasDb db)
{
    private sealed record ProductoParaPedido(decimal Precio, bool ControlaStock, int? StockDisponible);

    private const string ConsultaPedidos = """
        SELECT r.ReservaProductoId,r.ClienteId,r.NegocioId,r.Estado,r.Version,
            r.ModalidadEntrega,r.DireccionEntrega,r.DireccionEntregaId,r.SedeRecojoId,
            (SELECT CONCAT(sd.Nombre,N' · ',d.Linea) FROM dbo.Sede sd JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
                WHERE sd.SedeId=r.SedeRecojoId) AS SedeRecojoDireccion,
            TODATETIMEOFFSET(r.FechaReservaUtc,'+00:00') AS FechaReservaUtc,
            COALESCE((SELECT SUM(CONVERT(decimal(18,2),d.Cantidad)*d.PrecioUnitario)
                FROM dbo.DetalleReservaProducto d WHERE d.ReservaProductoId=r.ReservaProductoId),0) AS Total
        FROM dbo.ReservaProducto r
        """;

    private Task<PedidoItem?> Pedido(int id, CancellationToken ct) =>
        db.Database.SqlQueryRaw<PedidoItem>(ConsultaPedidos + " WHERE r.ReservaProductoId=@id",
            new SqlParameter("@id", id)).AsNoTracking().SingleOrDefaultAsync(ct);

    internal async Task<IResult> Reservar(SolicitarProductos datos, int cuenta, CancellationToken ct)
    {
        if (datos.ClaveOperacion == Guid.Empty || datos.Productos is null || datos.Productos.Count is < 1 or > 50
            || datos.Productos.Any(p => p.Cantidad is < 1 or > 10000)
            || datos.Productos.Select(p => p.ProductoId).Distinct().Count() != datos.Productos.Count)
            return Results.Problem("Indica una clave de operación y de 1 a 50 productos distintos con cantidades de 1 a 10000.", statusCode: 400);
        var modalidad=datos.ModalidadEntrega?.Trim().ToUpperInvariant();
        if (modalidad is not (null or "RECOJO" or "DOMICILIO")
            || (modalidad=="RECOJO" && (datos.SedeRecojoId is null || datos.DireccionEntregaId is not null))
            || (modalidad=="DOMICILIO" && (datos.DireccionEntregaId is null || datos.SedeRecojoId is not null))
            || (modalidad is null && (datos.DireccionEntregaId is not null || datos.SedeRecojoId is not null)))
            return Results.Problem("Elige recojo en una sede o entrega a una dirección propia.",statusCode:400);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        // Entra de a uno antes de tomar bloqueos sobre Negocio. Dos solicitudes podían
        // quedarse esperando al convertir simultáneamente sus bloqueos de tabla de IX a X.
        var recurso = $"Pedido:Negocio:{datos.NegocioId}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @lock int;
            EXEC @lock = sys.sp_getapplock
                @Resource={recurso}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
            IF @lock < 0 THROW 51005,N'No se pudo reservar el acceso al negocio. Reintenta.',1;
            """, ct);
        // Serializa con modificaciones del catálogo y otros pedidos del mismo negocio.
        var existe = await db.Database.SqlQuery<int>($"""
            SELECT n.NegocioId AS Value FROM dbo.Negocio n WITH(UPDLOCK,HOLDLOCK)
            JOIN dbo.Cuenta c ON c.CuentaId=n.PrestadorId WHERE n.NegocioId={datos.NegocioId} AND n.Estado='ACTIVO' AND c.Estado='ACTIVA'
            """).SingleOrDefaultAsync(ct);
        if (existe == 0) return Results.NotFound();
        if (await CompraNegocio.Vinculada(db, cuenta, datos.NegocioId, null, ct))
            return CompraNegocio.Prohibida();
        var anterior = await db.Database.SqlQuery<int>($"""
            SELECT ReservaProductoId AS Value FROM dbo.ReservaProducto WHERE ClaveOperacion={datos.ClaveOperacion} AND ClienteId={cuenta}
            """).SingleOrDefaultAsync(ct);
        if (anterior != 0)
        {
            var pedido = (await Pedido(anterior, ct))!;
            var lineas = await db.Database.SqlQuery<LineaProducto>($"SELECT ProductoId,Cantidad FROM dbo.DetalleReservaProducto WHERE ReservaProductoId={anterior}").ToListAsync(ct);
            return pedido.NegocioId == datos.NegocioId && pedido.ModalidadEntrega==modalidad
                && (modalidad!="RECOJO" || pedido.SedeRecojoId==datos.SedeRecojoId)
                && (modalidad!="DOMICILIO" || pedido.DireccionEntregaId==datos.DireccionEntregaId)
                && lineas.OrderBy(p => p.ProductoId).SequenceEqual(datos.Productos.OrderBy(p => p.ProductoId))
                ? Results.Ok(pedido) : Results.Conflict();
        }
        string? direccionEntrega=null;
        if(modalidad=="DOMICILIO")
        {
            direccionEntrega=await db.Database.SqlQuery<string>($"""
                SELECT d.Linea AS Value FROM dbo.Direccion d WHERE d.DireccionId={datos.DireccionEntregaId}
                    AND d.CuentaId={cuenta}
                """).SingleOrDefaultAsync(ct);
            if(direccionEntrega is null) return Results.Problem("Selecciona una dirección propia válida.",statusCode:400);
        }
        if(modalidad=="RECOJO" && !await db.Database.SqlQuery<int>($"""
            SELECT sd.SedeId AS Value FROM dbo.Sede sd WHERE sd.SedeId={datos.SedeRecojoId}
                AND sd.NegocioId={datos.NegocioId} AND sd.Activa=1
            """).AnyAsync(ct)) return Results.Problem("Selecciona una sede activa del negocio.",statusCode:400);
        var id = await Negocios.Escalar<int>(db, $"""
            INSERT dbo.ReservaProducto(ClaveOperacion,ClienteId,NegocioId,ModalidadEntrega,DireccionEntrega,DireccionEntregaId,SedeRecojoId)
                VALUES ({datos.ClaveOperacion},{cuenta},{datos.NegocioId},{modalidad},{direccionEntrega},{datos.DireccionEntregaId},{datos.SedeRecojoId});
            SELECT CONVERT(int,SCOPE_IDENTITY());
            """, ct);
        decimal total = 0;
        foreach (var linea in datos.Productos.OrderBy(p => p.ProductoId))
        {
            var producto = await db.Database.SqlQuery<ProductoParaPedido>($"""
                SELECT Precio,ControlaStock,StockDisponible
                FROM dbo.Producto WITH(UPDLOCK,HOLDLOCK) WHERE ProductoId={linea.ProductoId} AND NegocioId={datos.NegocioId} AND Activo=1
                """).SingleOrDefaultAsync(ct);
            if (producto is null || (producto.ControlaStock && (producto.StockDisponible is null || producto.StockDisponible < linea.Cantidad)))
                return Results.Problem("Producto no disponible o stock insuficiente.", statusCode: 409);
            total += producto.Precio * linea.Cantidad;
            if (total > Servicios.PrecioMaximo) return Results.Problem("El total excede el monto admitido.", statusCode: 400);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT dbo.DetalleReservaProducto(ReservaProductoId,ProductoId,Cantidad,PrecioUnitario,StockDescontado)
                    VALUES ({id},{linea.ProductoId},{linea.Cantidad},{producto.Precio},0);
                """, ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.HistorialReservaProducto(ReservaProductoId,Estado,CuentaId) VALUES ({id},'RESERVADA',{cuenta});
            """, ct);
        await tx.CommitAsync(ct);
        return Results.Created($"/api/reservas-productos/{id}", await Pedido(id, ct));
    }

    internal async Task<IResult> Mias(int cuenta, CancellationToken ct) =>
        Results.Ok(await db.Database.SqlQueryRaw<PedidoItem>(ConsultaPedidos + " WHERE r.ClienteId=@id ORDER BY r.ReservaProductoId DESC",
            new SqlParameter("@id", cuenta)).AsNoTracking().ToListAsync(ct));

    internal async Task<IResult> DelNegocio(int negocioId, int cuenta, CancellationToken ct)
    {
        if (!await AccesoNegocio.Puede(db, negocioId, cuenta, AccesoNegocio.Pedidos, ct)) return Results.NotFound();
        return Results.Ok(await db.Database.SqlQueryRaw<PedidoItem>(ConsultaPedidos + " WHERE r.NegocioId=@id ORDER BY r.ReservaProductoId DESC",
            new SqlParameter("@id", negocioId)).AsNoTracking().ToListAsync(ct));
    }
    internal async Task<IResult> Detalle(int id, int cuenta, CancellationToken ct)
    {
        var pedido = await Pedido(id, ct);
        if (pedido is null || (pedido.ClienteId != cuenta && !await AccesoNegocio.Puede(db, pedido.NegocioId, cuenta, AccesoNegocio.Pedidos, ct)))
            return Results.NotFound();
        var productos = await db.DetallesReservaProducto.AsNoTracking()
            .Where(d => d.ReservaProductoId == id)
            .Join(db.Productos.AsNoTracking(), d => d.ProductoId, p => p.ProductoId,
                (d, p) => new DetalleProducto(d.ProductoId, p.Nombre, d.Cantidad, d.PrecioUnitario))
            .ToListAsync(ct);
        return Results.Ok(new { Reserva = pedido, Productos = productos });
    }
    internal async Task<IResult> Estado(int id, CambioReserva datos, int cuenta, CancellationToken ct)
    {
        var estado = datos.Estado?.Trim().ToUpperInvariant();
        var motivo = DatosPerfil.Opcional(datos.Motivo);
        if (estado is not ("ENTREGADA" or "CANCELADA") || datos.Version?.Length != 8 || motivo?.Length > 200
            || (estado == "CANCELADA" && motivo is null)) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var pedido = await Pedido(id, ct);
        if (pedido is null) return Results.NotFound();
        var propio = await AccesoNegocio.Puede(db, pedido.NegocioId, cuenta, AccesoNegocio.Pedidos, ct);
        if (!propio && pedido.ClienteId != cuenta) return Results.NotFound();
        if (!propio && estado == "ENTREGADA") return Results.Forbid();
        if (estado == "ENTREGADA" && !await db.Database.SqlQuery<int>($"""
            SELECT 1 AS Value FROM dbo.Pago WHERE ReservaProductoId={id} AND Estado='APROBADO'
            """).AnyAsync(ct))
            return Results.Problem("El pedido debe estar pagado antes de marcar la entrega.", statusCode: 409);
        if (pedido.Estado == estado) return Results.Ok(pedido);
        if (pedido.Estado != "RESERVADA" || !pedido.Version.SequenceEqual(datos.Version))
            return Results.Problem("La reserva cambió o ya es final.", statusCode: 409);
        // El cambio condicional asegura que una cancelación restituya existencias una sola vez.
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.ReservaProducto SET Estado={estado} WHERE ReservaProductoId={id} AND Version={datos.Version} AND Estado='RESERVADA';
            """, ct);
        if (changed == 0) return Results.Conflict();
        if (estado == "CANCELADA")
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE p SET StockDisponible=p.StockDisponible+d.Cantidad
                FROM dbo.Producto p JOIN dbo.DetalleReservaProducto d ON d.ProductoId=p.ProductoId
                WHERE d.ReservaProductoId={id} AND d.StockDescontado=1;
                """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.HistorialReservaProducto(ReservaProductoId,Estado,CuentaId,Motivo) VALUES ({id},{estado},{cuenta},{motivo})
            """, ct);
        await tx.CommitAsync(ct);
        return Results.Ok(await Pedido(id, ct));
    }
}

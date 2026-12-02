using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class PagosServicio(ReservasDb db)
{
    private static bool Pagable(OrigenPago origen) => origen.Estado is "CONFIRMADA" or "ATENDIDA" or "RESERVADA" or "ENTREGADA";

    internal async Task<IResult> Crear(SolicitarPago datos, int cuenta, CancellationToken ct)
    {
        var metodo = datos.MetodoPago?.Trim().ToUpperInvariant();
        if ((datos.ReservaId is null) == (datos.ReservaProductoId is null) || datos.ReservaId is <= 0 || datos.ReservaProductoId is <= 0
            || datos.ClaveOperacion == Guid.Empty || metodo is not ("TARJETA" or "YAPE" or "PLIN" or "TRANSFERENCIA")) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var origen = await Pagos.Origen(db, datos.ReservaId, datos.ReservaProductoId, ct);
        if (origen is null || origen.ClienteId != cuenta) return Results.NotFound();
        var anterior = await db.Database.SqlQuery<int>($"SELECT PagoId AS Value FROM dbo.Pago WHERE ClaveOperacion={datos.ClaveOperacion}").SingleOrDefaultAsync(ct);
        if (anterior != 0)
        {
            var pago = (await Pagos.Buscar(db, anterior, ct))!;
            return pago.ReservaId == datos.ReservaId && pago.ReservaProductoId == datos.ReservaProductoId && pago.MetodoPago == metodo
                ? Results.Ok(pago) : Results.Conflict();
        }
        if (!Pagable(origen)) return Results.Problem("La reserva debe estar aceptada y no cancelada.", statusCode: 409);
        var aprobado = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Pago WHERE Estado='APROBADO' AND (ReservaId={datos.ReservaId} OR ReservaProductoId={datos.ReservaProductoId})
            """).SingleAsync(ct);
        if (aprobado > 0) return Results.Conflict();
        var id = await Negocios.Escalar<int>(db, $"""
            INSERT dbo.Pago(ReservaId,ReservaProductoId,Monto,MetodoPago,ClaveOperacion,Simulado)
            VALUES ({datos.ReservaId},{datos.ReservaProductoId},{origen.Monto},{metodo},{datos.ClaveOperacion},1);
            SELECT CONVERT(int,SCOPE_IDENTITY());
            """, ct);
        await tx.CommitAsync(ct);
        return Results.Created($"/api/pagos/{id}", await Pagos.Buscar(db, id, ct));
    }

    internal async Task<IResult> Simular(int id, NotificacionSimulada datos, int cuenta, CancellationToken ct)
    {
        if (datos.EventoId == Guid.Empty) return Results.Problem("Indica un EventoId válido.", statusCode: 400);
        var numero = datos.NumeroTarjeta is { Length: <= 32 } tarjeta
            ? string.Concat(tarjeta.Where(c => !char.IsWhiteSpace(c))) : null;
        var resultado = numero switch
        {
            "4000000000000001" => "APROBADO",
            "4000000000000002" => "RECHAZADO",
            _ => null
        };
        if (resultado is null) return Results.Problem("Usa uno de los números de tarjeta de prueba indicados en el simulador.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var pago = await Pagos.Buscar(db, id, ct);
        if (pago is null || !pago.Simulado) return Results.NotFound();
        var origen = await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct);
        if (origen?.ClienteId != cuenta) return Results.NotFound();
        var evento = await db.Database.SqlQuery<EventoPagoItem>($"SELECT EventoId,PagoId,Resultado,CuentaId,FechaUtc FROM dbo.EventoPago WHERE EventoId={datos.EventoId}").SingleOrDefaultAsync(ct);
        if (evento is not null) return evento.PagoId == id && evento.Resultado == resultado ? Results.Ok(await Pagos.Buscar(db, id, ct)) : Results.Conflict();
        pago = (await Pagos.Buscar(db, id, ct))!;
        if (pago.Estado != "PENDIENTE" || !Pagable(origen)) return Results.Conflict();
        if (resultado == "APROBADO" && pago.ReservaProductoId is int pedidoId)
        {
            var lineas = await db.Database.SqlQuery<StockPagoLinea>($"""
                SELECT d.ProductoId,d.Cantidad FROM dbo.DetalleReservaProducto d
                WHERE d.ReservaProductoId={pedidoId} AND d.StockDescontado=0 ORDER BY d.ProductoId
                """).ToListAsync(ct);
            foreach (var linea in lineas)
            {
                var actualizadas = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE dbo.Producto SET StockDisponible=StockDisponible-{linea.Cantidad}
                    WHERE ProductoId={linea.ProductoId} AND ControlaStock=1 AND StockDisponible>={linea.Cantidad};
                    """, ct);
                var controla = await db.Database.SqlQuery<int>($"""
                    SELECT CONVERT(int,ControlaStock) AS Value FROM dbo.Producto WHERE ProductoId={linea.ProductoId}
                    """).SingleAsync(ct);
                if (controla == 1 && actualizadas != 1)
                    return Results.Problem("Stock insuficiente al confirmar el pago. Actualiza el pedido.", statusCode: 409);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE d SET StockDescontado=p.ControlaStock
                FROM dbo.DetalleReservaProducto d JOIN dbo.Producto p ON p.ProductoId=d.ProductoId
                WHERE d.ReservaProductoId={pedidoId} AND d.StockDescontado=0;
                """, ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.Pago SET Estado={resultado},ReferenciaPasarela={"SIM-" + datos.EventoId.ToString("N")},FechaEstadoUtc=SYSUTCDATETIME() WHERE PagoId={id};
            INSERT dbo.EventoPago(EventoId,PagoId,Resultado,CuentaId) VALUES ({datos.EventoId},{id},{resultado},{cuenta});
            """, ct);
        if (resultado == "APROBADO" && pago.ReservaProductoId is int productoPedidoId)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT dbo.NotificacionCompra(PagoId,CuentaId,Titulo,Mensaje)
                SELECT {id},destino.CuentaId,N'Nuevo pedido pagado',
                    CONCAT(N'El pedido #',{productoPedidoId},N' recibió un pago de S/ ',CONVERT(nvarchar(40),{pago.Monto}),N'.')
                FROM (SELECT rp.ClienteId AS CuentaId FROM dbo.ReservaProducto rp WHERE rp.ReservaProductoId={productoPedidoId}
                      UNION SELECT n.PrestadorId FROM dbo.ReservaProducto rp JOIN dbo.Negocio n ON n.NegocioId=rp.NegocioId
                      WHERE rp.ReservaProductoId={productoPedidoId}) destino;
                """, ct);
        await tx.CommitAsync(ct);
        return Results.Ok(await Pagos.Buscar(db, id, ct));
    }
    private sealed record StockPagoLinea(int ProductoId, int Cantidad);

    internal async Task<IResult> Reembolsar(int id, SolicitarReembolso datos, int cuenta, CancellationToken ct)
    {
        var motivo = DatosPerfil.Opcional(datos.Motivo);
        if (motivo is null || motivo.Length > 200) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pago = await Pagos.Buscar(db, id, ct);
        if (pago is null || !pago.Simulado) return Results.NotFound();
        var origen = await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct);
        if (origen?.PrestadorId != cuenta) return Results.NotFound();
        var anterior = await LeerReembolso(id, ct);
        if (anterior is not null) return Results.Ok(anterior);
        pago = (await Pagos.Buscar(db, id, ct))!;
        if (pago.Estado != "APROBADO") return Results.Conflict();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.Pago SET Estado='REEMBOLSADO',FechaEstadoUtc=SYSUTCDATETIME() WHERE PagoId={id};
            INSERT dbo.Reembolso(PagoId,CuentaId,Monto,Motivo) VALUES ({id},{cuenta},{pago.Monto},{motivo});
            """, ct);
        await tx.CommitAsync(ct);
        return Results.Ok(await LeerReembolso(id, ct));
    }
    private Task<ReembolsoItem?> LeerReembolso(int id, CancellationToken ct) =>
        db.Database.SqlQuery<ReembolsoItem>($"SELECT ReembolsoId,PagoId,Monto,Motivo,FechaUtc FROM dbo.Reembolso WHERE PagoId={id}").SingleOrDefaultAsync(ct);

    internal async Task<IResult> Listar(int cuenta, CancellationToken ct) => Results.Ok(
        await db.Database.SqlQueryRaw<PagoItem>(Pagos.Columnas + "\n" + """
            LEFT JOIN dbo.Reserva r ON r.ReservaId=p.ReservaId LEFT JOIN dbo.Servicio s ON s.ServicioId=r.ServicioId
            LEFT JOIN dbo.ReservaProducto rp ON rp.ReservaProductoId=p.ReservaProductoId
            JOIN dbo.Negocio n ON n.NegocioId=COALESCE(s.NegocioId,rp.NegocioId)
            WHERE COALESCE(r.ClienteId,rp.ClienteId)=@id OR n.PrestadorId=@id ORDER BY p.PagoId DESC
            """, new Microsoft.Data.SqlClient.SqlParameter("@id", cuenta)).AsNoTracking().ToListAsync(ct));
    internal async Task<IResult> Detalle(int id, int cuenta, CancellationToken ct)
    {
        var pago = await Pagos.Buscar(db, id, ct);
        return pago is not null && Pagos.Acceso(await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct), cuenta) ? Results.Ok(pago) : Results.NotFound();
    }
    internal async Task<IResult> Eventos(int id, int cuenta, CancellationToken ct)
    {
        var pago = await Pagos.Buscar(db, id, ct);
        if (pago is null || !Pagos.Acceso(await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct), cuenta)) return Results.NotFound();
        var eventos = await db.EventosPago.AsNoTracking()
            .Where(e => e.PagoId == id)
            .Select(e => new EventoPagoItem(e.EventoId, e.PagoId, e.Resultado, e.CuentaId, e.FechaUtc))
            .ToListAsync(ct);
        return Results.Ok(eventos);
    }
    internal async Task<IResult> ConsultarReembolso(int id, int cuenta, CancellationToken ct)
    {
        var pago = await Pagos.Buscar(db, id, ct);
        if (pago is null || !Pagos.Acceso(await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct), cuenta)) return Results.NotFound();
        var reembolso = await LeerReembolso(id, ct);
        return reembolso is null ? Results.NotFound() : Results.Ok(reembolso);
    }
}

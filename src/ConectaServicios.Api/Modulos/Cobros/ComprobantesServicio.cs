using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class ComprobantesServicio(ReservasDb db)
{
    private Task<ComprobanteItem?> Buscar(int id, CancellationToken ct) =>
        db.Database.SqlQuery<ComprobanteItem>($"""
            SELECT ComprobanteId,PagoId,TipoComprobante,Serie,Correlativo,EmisorRuc,EmisorRazonSocial,
                ReceptorTipoDocumento,ReceptorNumeroDocumento,ReceptorNombre,
                TODATETIMEOFFSET(FechaEmisionUtc,'+00:00') AS FechaEmisionUtc,Simulado
            FROM dbo.ComprobanteTributario WHERE PagoId={id}
            """).AsNoTracking().SingleOrDefaultAsync(ct);

    internal async Task<IResult> Emitir(int id, EmitirComprobante datos, int cuenta, CancellationToken ct)
    {
        var serie = datos.Serie?.Trim().ToUpperInvariant() ?? "";
        var tipo = datos.ReceptorTipoDocumento?.Trim().ToUpperInvariant() ?? "";
        var numero = datos.ReceptorNumeroDocumento?.Trim() ?? "";
        var nombre = datos.ReceptorNombre?.Trim() ?? "";
        var valido = tipo switch
        {
            "DNI" => Regex.IsMatch(numero, "^[0-9]{8}$"),
            "RUC" => Regex.IsMatch(numero, "^[12][0-9]{10}$"),
            "CE" or "PASAPORTE" => Regex.IsMatch(numero, "^[A-Za-z0-9]{5,12}$"),
            _ => false
        };
        if (!Regex.IsMatch(serie, "^[BF][0-9]{3}$") || !valido || nombre.Length is < 1 or > 150 || (serie.StartsWith('F') && tipo != "RUC"))
            return Results.Problem("Revisa serie B001/F001 y datos del receptor. La factura requiere RUC.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pago = await Pagos.Buscar(db, id, ct);
        if (pago is null || !pago.Simulado) return Results.NotFound();
        var origen = await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct);
        if (origen?.PrestadorId != cuenta) return Results.NotFound();
        var anterior = await Buscar(id, ct);
        if (anterior is not null)
            return anterior.Serie == serie && anterior.ReceptorTipoDocumento == tipo && anterior.ReceptorNumeroDocumento == numero
                && anterior.ReceptorNombre == nombre ? Results.Ok(anterior) : Results.Conflict();
        pago = (await Pagos.Buscar(db, id, ct))!;
        if (pago.Estado != "APROBADO") return Results.Problem("Solo se emiten comprobantes para pagos aprobados.", statusCode: 409);
        var emisor = await db.Database.SqlQuery<EmisorComprobante>($"""
            SELECT p.Ruc,COALESCE(p.RazonSocial,CONCAT_WS(N' ',c.Nombres,c.ApellidoPaterno,c.ApellidoMaterno)) AS Nombre
            FROM dbo.Prestador p JOIN dbo.Cuenta c ON c.CuentaId=p.CuentaId WHERE p.CuentaId={cuenta}
            """).SingleAsync(ct);
        if (emisor.Ruc is null) return Results.Problem("Completa el RUC del perfil de prestador.", statusCode: 409);
        var recurso = $"Comprobante:{emisor.Ruc}:{serie}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @lock int;
            EXEC @lock=sys.sp_getapplock @Resource={recurso},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
            IF @lock<0 THROW 51005,N'No se pudo obtener la numeración. Reintenta.',1;
            INSERT dbo.ComprobanteTributario(PagoId,Serie,Correlativo,EmisorRuc,EmisorRazonSocial,
                ReceptorTipoDocumento,ReceptorNumeroDocumento,ReceptorNombre,Simulado)
            SELECT {id},{serie},COALESCE(MAX(Correlativo),0)+1,{emisor.Ruc},{emisor.Nombre},{tipo},{numero},{nombre},1
            FROM dbo.ComprobanteTributario WHERE EmisorRuc={emisor.Ruc} AND Serie={serie};
            """, ct);
        await tx.CommitAsync(ct);
        return Results.Created($"/api/pagos/{id}/comprobante", await Buscar(id, ct));
    }

    internal async Task<IResult> Consultar(int id, int cuenta, CancellationToken ct)
    {
        var pago = await Pagos.Buscar(db, id, ct);
        if (pago is null || !Pagos.Acceso(await Pagos.Origen(db, pago.ReservaId, pago.ReservaProductoId, ct), cuenta)) return Results.NotFound();
        var documento = await db.ComprobantesTributarios.AsNoTracking()
            .Where(c => c.PagoId == id)
            .Select(c => new ComprobanteItem(c.ComprobanteId, c.PagoId, c.TipoComprobante, c.Serie, c.Correlativo,
                c.EmisorRuc, c.EmisorRazonSocial, c.ReceptorTipoDocumento, c.ReceptorNumeroDocumento, c.ReceptorNombre,
                new DateTimeOffset(DateTime.SpecifyKind(c.FechaEmisionUtc, DateTimeKind.Utc)), c.Simulado))
            .SingleOrDefaultAsync(ct);
        return documento is null ? Results.NotFound() : Results.Ok(documento);
    }
}

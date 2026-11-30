using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class ValoracionesServicio(ReservasDb db)
{
    internal async Task<bool> Crear(int id, int cuentaId, byte calificacion, string? comentario, CancellationToken ct)
    {
        var filas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.Valoracion(ReservaId,Calificacion,Comentario)
            SELECT ReservaId,{calificacion},{comentario} FROM dbo.Reserva
            WHERE ReservaId={id} AND ClienteId={cuentaId}
            """, ct);
        return filas != 0;
    }

    internal async Task<(int Total, decimal Promedio, List<ValoracionItem> Items)> Consultar(
        int? servicioId, int? negocioId, int page, CancellationToken ct)
    {
        var query = db.Valoraciones.FromSqlInterpolated($"""
            SELECT v.ReservaId,v.Calificacion,v.Comentario,v.FechaValoracionUtc
            FROM dbo.Valoracion v JOIN dbo.Reserva r ON r.ReservaId=v.ReservaId JOIN dbo.Servicio s ON s.ServicioId=r.ServicioId
            WHERE ({servicioId} IS NULL OR s.ServicioId={servicioId}) AND ({negocioId} IS NULL OR s.NegocioId={negocioId})
            """).AsNoTracking();
        var total = await query.CountAsync(ct);
        var promedio = total == 0 ? 0 : await query.AverageAsync(v => (decimal)v.Calificacion, ct);
        var items = await query.OrderByDescending(v => v.FechaValoracionUtc).Skip((page - 1) * 20).Take(20)
            .Select(v => new ValoracionItem(v.Calificacion, v.Comentario,
                new DateTimeOffset(DateTime.SpecifyKind(v.FechaValoracionUtc, DateTimeKind.Utc))))
            .ToListAsync(ct);
        return (total, promedio, items);
    }
}

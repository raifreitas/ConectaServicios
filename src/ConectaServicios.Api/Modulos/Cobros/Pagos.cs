using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal static class Pagos
{
    internal static async ValueTask<object?> SoloSimulacion(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment()
            || !services.GetRequiredService<IConfiguration>().GetValue<bool>("Simulacion:Habilitada"))
            return Results.Problem("La simulación local está deshabilitada.", statusCode: 403);
        return await next(context);
    }

    internal const string Columnas = """
        SELECT p.PagoId,p.ReservaId,p.ReservaProductoId,p.Monto,p.MetodoPago,p.Estado,p.ReferenciaPasarela,
            TODATETIMEOFFSET(p.FechaPagoUtc,'+00:00') AS FechaPagoUtc,
            TODATETIMEOFFSET(p.FechaEstadoUtc,'+00:00') AS FechaEstadoUtc,p.Simulado FROM dbo.Pago p
        """;
    internal static Task<PagoItem?> Buscar(ReservasDb db, int id, CancellationToken ct) =>
        db.Database.SqlQueryRaw<PagoItem>(Columnas + " WHERE p.PagoId=@id", new Microsoft.Data.SqlClient.SqlParameter("@id", id)).AsNoTracking().SingleOrDefaultAsync(ct);

    // El bloqueo de la reserva serializa intentos, aprobación y cancelación.
    internal static async Task<OrigenPago?> Origen(ReservasDb db, int? reserva, int? producto, CancellationToken ct)
    {
        if (reserva is not null)
            return await db.Database.SqlQuery<OrigenPago>($"""
                SELECT r.ClienteId,n.PrestadorId,r.PrecioAcordado AS Monto,r.Estado
                FROM dbo.Reserva r WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Servicio s ON s.ServicioId=r.ServicioId
                JOIN dbo.Negocio n ON n.NegocioId=s.NegocioId WHERE r.ReservaId={reserva}
                """).SingleOrDefaultAsync(ct);
        return await db.Database.SqlQuery<OrigenPago>($"""
            SELECT r.ClienteId,n.PrestadorId,r.Estado,
                (SELECT SUM(CONVERT(decimal(18,2),d.Cantidad)*d.PrecioUnitario) FROM dbo.DetalleReservaProducto d
                    WHERE d.ReservaProductoId=r.ReservaProductoId) AS Monto
            FROM dbo.ReservaProducto r WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Negocio n ON n.NegocioId=r.NegocioId
            WHERE r.ReservaProductoId={producto}
            """).SingleOrDefaultAsync(ct);
    }
    internal static bool Acceso(OrigenPago? origen, int cuenta) => origen is not null && (origen.ClienteId == cuenta || origen.PrestadorId == cuenta);
}

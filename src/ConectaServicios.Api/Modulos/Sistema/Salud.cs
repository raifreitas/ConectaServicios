using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal static class Salud
{
    internal static void MapSalud(this WebApplication app)
    {
        app.MapGet("/health/live", () => Results.Ok(new { Estado = "Activo" })).WithTags("Salud");
        app.MapGet("/health/ready", async (ReservasDb db, ILogger<ReservasDb> logger, CancellationToken ct) =>
        {
            try
            {
                var lista = await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS Value FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Empleados.v1'
                    """).SingleAsync(ct) == 1;
                return lista ? Results.Ok(new { Estado = "Disponible", Esquema = "008" })
                    : Results.Problem("Falta aplicar la migración 008.", statusCode: 503);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "No se pudo verificar la base de datos.");
                return Results.Problem("La base de datos no está disponible.", statusCode: 503);
            }
        }).WithTags("Salud");
    }
}

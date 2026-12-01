using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal static class CompraNegocio
{
    internal const string FiltroCatalogo = """
        AND (@comprador IS NULL OR (n.PrestadorId<>@comprador AND NOT EXISTS (
            SELECT 1 FROM dbo.EmpleadoNegocio e
            WHERE e.NegocioId=n.NegocioId AND e.CuentaId=@comprador AND e.Activo=1)))
        """;

    internal static SqlParameter Parametro(int? cuentaId) =>
        new("@comprador", SqlDbType.Int) { Value = (object?)cuentaId ?? DBNull.Value };

    internal static int? Comprador(HttpContext contexto)
    {
        contexto.Response.Headers.Append("Vary", "Authorization");
        if (contexto.User.Identity?.IsAuthenticated != true) return null;
        contexto.Response.Headers.CacheControl = "private, no-store";
        return contexto.User.IdCuenta();
    }

    internal static async Task<bool> Vinculada(ReservasDb db, int? comprador, int? negocioId, int? servicioId, CancellationToken ct)
    {
        if (comprador is null) return false;
        const string sql = """
            SELECT n.NegocioId AS Value FROM dbo.Negocio n WITH(HOLDLOCK)
            WHERE n.NegocioId=COALESCE(@negocio,(SELECT s.NegocioId FROM dbo.Servicio s WHERE s.ServicioId=@servicio))
            AND (n.PrestadorId=@comprador OR EXISTS (SELECT 1 FROM dbo.EmpleadoNegocio e WITH(HOLDLOCK)
                WHERE e.NegocioId=n.NegocioId AND e.CuentaId=@comprador AND e.Activo=1))
            """;
        return await db.Database.SqlQueryRaw<int>(sql, Parametro(comprador),
            new SqlParameter("@negocio", SqlDbType.Int) { Value = (object?)negocioId ?? DBNull.Value },
            new SqlParameter("@servicio", SqlDbType.Int) { Value = (object?)servicioId ?? DBNull.Value }).AnyAsync(ct);
    }

    internal static IResult Prohibida() => Results.Problem(
        "No puedes comprar ni reservar en un negocio del que eres titular o empleado activo", statusCode: 403);
}

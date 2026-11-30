using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ConectaServicios.Api;

internal static class Negocios
{
    internal static async Task<bool> BloquearNegocio(ReservasDb db, int negocioId, int prestadorId, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            SELECT NegocioId AS Value FROM dbo.Negocio WITH (UPDLOCK,HOLDLOCK)
            WHERE NegocioId={negocioId} AND PrestadorId={prestadorId}
            """).SingleOrDefaultAsync(ct) != 0;

    internal static async Task<bool> EsPropietario(ReservasDb db, int negocioId, int prestadorId, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Negocio WHERE NegocioId={negocioId} AND PrestadorId={prestadorId}
            """).SingleAsync(ct) == 1;

    internal static async Task<T> Escalar<T>(ReservasDb db, FormattableString sql, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var cerrarConexion = connection.State != ConnectionState.Open;
        if (cerrarConexion) await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql.Format;
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            for (var i = 0; i < sql.ArgumentCount; i++)
            {
                command.CommandText = command.CommandText.Replace("{" + i + "}", "@p" + i, StringComparison.Ordinal);
                var parameter = command.CreateParameter();
                parameter.ParameterName = $"@p{i}";
                parameter.Value = sql.GetArgument(i) ?? DBNull.Value;
                command.Parameters.Add(parameter);
            }
            var value = await command.ExecuteScalarAsync(ct);
            return (T)Convert.ChangeType(value!, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            if (cerrarConexion) await db.Database.CloseConnectionAsync();
        }
    }
}

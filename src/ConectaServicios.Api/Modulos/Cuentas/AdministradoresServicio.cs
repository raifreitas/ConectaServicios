using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class AdministradoresServicio(ReservasDb db)
{
    internal enum Fallo
    {
        NoDisponible,
        Duplicado
    }

    internal Task<List<PerfilAdministrador>> Listar(int numero, CancellationToken ct) =>
        (from a in db.Administradores.AsNoTracking()
         join c in db.Cuentas on a.CuentaId equals c.CuentaId
         orderby a.CuentaId
         select new { Administrador = a, Cuenta = c })
        .Skip((numero - 1) * 50).Take(50)
        .Select(f => new PerfilAdministrador(f.Administrador.CuentaId, f.Cuenta.Correo, f.Cuenta.Nombres, f.Cuenta.ApellidoPaterno,
            new DateTimeOffset(DateTime.SpecifyKind(f.Administrador.FechaAsignacionUtc, DateTimeKind.Utc)), f.Administrador.AsignadoPorCuentaId))
        .ToListAsync(ct);

    internal async Task<Fallo?> Asignar(int cuentaId, int asignadorId, CancellationToken ct)
    {
        // Bloquea también al asignador durante la escritura para impedir una asignación con privilegios revocados.
        try
        {
            var filas = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT dbo.Administrador(CuentaId,AsignadoPorCuentaId)
                SELECT destino.CuentaId,{asignadorId}
                FROM dbo.Cuenta destino WITH (HOLDLOCK)
                WHERE destino.CuentaId={cuentaId} AND destino.Estado='ACTIVA'
                  AND EXISTS (SELECT 1 FROM dbo.Administrador a WITH (HOLDLOCK)
                    JOIN dbo.Cuenta c WITH (HOLDLOCK) ON c.CuentaId=a.CuentaId
                    WHERE a.CuentaId={asignadorId} AND c.Estado='ACTIVA')
                """, ct);
            return filas == 0 ? Fallo.NoDisponible : null;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Fallo.Duplicado;
        }
    }
}

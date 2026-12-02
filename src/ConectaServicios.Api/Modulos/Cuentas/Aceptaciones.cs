using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal static class Aceptaciones
{
    internal const string Version = "2026-12-02";

    internal static Task Registrar(ReservasDb db, int cuentaId, string tipo, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.AceptacionCuenta(CuentaId,Tipo,Version) VALUES ({cuentaId},{tipo},{Version});
            """, ct);
}

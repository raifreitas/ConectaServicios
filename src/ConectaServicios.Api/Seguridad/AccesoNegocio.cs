using Microsoft.EntityFrameworkCore;
namespace ConectaServicios.Api;

internal static class AccesoNegocio
{
    internal const string Agenda = "AGENDA";
    internal const string Reservas = "RESERVAS";
    internal const string Pedidos = "PEDIDOS";

    // HOLDLOCK mantiene la autorización hasta terminar una escritura transaccional.
    // La revocación y el cambio de rol esperan a las operaciones ya autorizadas.
    internal static async Task<bool> Puede(ReservasDb db, int negocioId, int cuentaId, string permiso, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Negocio n
            WHERE n.NegocioId={negocioId} AND (
                (n.PrestadorId={cuentaId} AND EXISTS (SELECT 1 FROM dbo.Prestador p
                    WHERE p.CuentaId=n.PrestadorId AND p.EstadoSolicitud='APROBADO')) OR (
                    n.Estado='ACTIVO'
                    AND EXISTS(SELECT 1 FROM dbo.Cuenta titular WHERE titular.CuentaId=n.PrestadorId AND titular.Estado='ACTIVA')
                    AND EXISTS(SELECT 1 FROM dbo.EmpleadoNegocio e WITH(HOLDLOCK)
                        JOIN dbo.Cuenta c ON c.CuentaId=e.CuentaId
                        WHERE e.NegocioId=n.NegocioId AND e.CuentaId={cuentaId} AND e.Activo=1 AND c.Estado='ACTIVA'
                            AND (({permiso} IN ('AGENDA','RESERVAS') AND e.Rol IN ('RECEPCIONISTA','ENCARGADO'))
                                OR ({permiso}='PEDIDOS' AND e.Rol IN ('PEDIDOS','ENCARGADO'))))))
            """).SingleAsync(ct) == 1;

    internal static async Task<bool> BloquearAgenda(ReservasDb db, int negocioId, int cuentaId, CancellationToken ct)
    {
        var existe = await db.Database.SqlQuery<int>($"""
            SELECT NegocioId AS Value FROM dbo.Negocio WITH(UPDLOCK,HOLDLOCK) WHERE NegocioId={negocioId}
            """).SingleOrDefaultAsync(ct);
        return existe != 0 && await Puede(db, negocioId, cuentaId, Agenda, ct);
    }
}

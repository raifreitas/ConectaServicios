using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class CuentasServicio(ReservasDb db)
{
    internal enum FalloEdicion
    {
        DatosInvalidos,
        TelefonoInvalido,
        CorreoDuplicado
    }

    internal Task<PerfilCuenta> Perfil(int id, CancellationToken ct) =>
        db.Database.SqlQuery<PerfilCuenta>($"""
            SELECT c.CuentaId,c.Correo,c.Nombres,c.ApellidoPaterno,c.ApellidoMaterno,c.Telefono,c.Estado,
                CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.Cliente p WHERE p.CuentaId=c.CuentaId) THEN 1 ELSE 0 END AS bit) AS EsCliente,
                CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.Prestador p WHERE p.CuentaId=c.CuentaId AND p.EstadoSolicitud='APROBADO') THEN 1 ELSE 0 END AS bit) AS EsPrestador,
                CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.Administrador p WHERE p.CuentaId=c.CuentaId) THEN 1 ELSE 0 END AS bit) AS EsAdministrador
            FROM dbo.Cuenta c WHERE c.CuentaId={id}
            """).SingleAsync(ct);

    internal async Task<(PerfilCuenta? Perfil, FalloEdicion? Fallo)> Editar(EditarPerfil datos, int id, CancellationToken ct)
    {
        var correo = datos.Correo?.Trim().ToLowerInvariant();
        var nombres = datos.Nombres?.Trim();
        var paterno = datos.ApellidoPaterno?.Trim();
        var materno = DatosPerfil.Opcional(datos.ApellidoMaterno);
        var telefono = DatosPerfil.Opcional(datos.Telefono);
        if (!DatosPerfil.CorreoValido(correo) || !DatosPerfil.NombresValidos(nombres, paterno, materno))
            return (null, FalloEdicion.DatosInvalidos);
        if (telefono is not null && (telefono.Length is < 6 or > 16 || !telefono.All(c => c is >= '0' and <= '9' or '+')))
            return (null, FalloEdicion.TelefonoInvalido);

        var cuenta = await db.Cuentas.SingleAsync(c => c.CuentaId == id, ct);
        cuenta.Correo = correo!;
        cuenta.Nombres = nombres!;
        cuenta.ApellidoPaterno = paterno!;
        cuenta.ApellidoMaterno = materno;
        cuenta.Telefono = telefono;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return (null, FalloEdicion.CorreoDuplicado);
        }
        return (await Perfil(cuenta.CuentaId, ct), null);
    }

    internal async Task<PerfilCuenta?> ActivarCliente(int id, CancellationToken ct)
    {
        db.Clientes.Add(new Cliente { CuentaId = id });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return null;
        }
        return await Perfil(id, ct);
    }
}

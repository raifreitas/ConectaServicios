using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class PrestadoresServicio(ReservasDb db)
{
    internal enum Fallo
    {
        TipoInvalido,
        DocumentoInvalido,
        DniInvalido,
        RucInvalido,
        DatosIncompletos,
        Duplicado,
        AceptacionesFaltantes
    }

    internal enum FalloRevision { SinPermiso, NoExiste, YaRevisada }

    internal async Task<SolicitudPrestador?> Estado(int id, CancellationToken ct)
    {
        var solicitud = await db.Prestadores.AsNoTracking().Where(p => p.CuentaId == id)
            .Select(p => new { p.EstadoSolicitud, p.FechaAltaUtc, p.FechaRevisionUtc, p.MotivoRevision })
            .SingleOrDefaultAsync(ct);
        return solicitud is null ? null : new(solicitud.EstadoSolicitud, Utc(solicitud.FechaAltaUtc),
            solicitud.FechaRevisionUtc is { } fecha ? Utc(fecha) : null, solicitud.MotivoRevision);
    }

    internal async Task<List<SolicitudPrestadorPendiente>> Pendientes(int pagina, CancellationToken ct)
    {
        var filas = await (from p in db.Prestadores.AsNoTracking()
            join c in db.Cuentas.AsNoTracking() on p.CuentaId equals c.CuentaId
            where p.EstadoSolicitud == "PENDIENTE"
            orderby p.FechaAltaUtc, p.CuentaId
            select new { Prestador = p, c.Correo, c.Nombres, c.ApellidoPaterno })
            .Skip((pagina - 1) * 50).Take(50).ToListAsync(ct);
        return filas.Select(f => new SolicitudPrestadorPendiente(Datos(f.Prestador), f.Correo, f.Nombres, f.ApellidoPaterno)).ToList();
    }

    internal async Task<FalloRevision?> Revisar(int id, int administrador, string? motivo, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var autorizado = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Administrador a WITH (HOLDLOCK)
            JOIN dbo.Cuenta c WITH (HOLDLOCK) ON c.CuentaId=a.CuentaId
            WHERE a.CuentaId={administrador} AND c.Estado='ACTIVA'
            """).SingleAsync(ct);
        if (autorizado == 0) return FalloRevision.SinPermiso;

        var estado = motivo is null ? "APROBADO" : "RECHAZADO";
        var filas = await db.Prestadores.Where(p => p.CuentaId == id && p.EstadoSolicitud == "PENDIENTE")
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.EstadoSolicitud, estado)
                .SetProperty(p => p.FechaRevisionUtc, DateTime.UtcNow)
                .SetProperty(p => p.AdministradorRevisionId, administrador)
                .SetProperty(p => p.MotivoRevision, motivo), ct);
        if (filas == 0)
            return await db.Prestadores.AnyAsync(p => p.CuentaId == id, ct) ? FalloRevision.YaRevisada : FalloRevision.NoExiste;

        await tx.CommitAsync(ct);
        return null;
    }

    private static DateTimeOffset Utc(DateTime fecha) => new(DateTime.SpecifyKind(fecha, DateTimeKind.Utc));

    private static PerfilPrestador Datos(Prestador p) => new(p.CuentaId, p.TipoPrestador, p.TipoDocumento,
        p.NumeroDocumento, p.Ruc, p.RazonSocial, Utc(p.FechaAltaUtc));

    internal async Task<PerfilPrestador> Perfil(int id, CancellationToken ct)
    {
        var prestador = await db.Prestadores.AsNoTracking().SingleAsync(p => p.CuentaId == id, ct);
        return Datos(prestador);
    }

    internal async Task<(PerfilPrestador? Perfil, Fallo? Error)> Guardar(DatosPrestador datos, int id, bool crear,
        CancellationToken ct)
    {
        if (crear && (!datos.AceptaCondicionesVendedor || !datos.AceptaPublicacion || !datos.AceptaPedidos))
            return (null, Fallo.AceptacionesFaltantes);
        var tipo = datos.TipoPrestador?.Trim().ToUpperInvariant();
        var documento = DatosPerfil.Opcional(datos.TipoDocumento)?.ToUpperInvariant();
        var numero = DatosPerfil.Opcional(datos.NumeroDocumento);
        var ruc = DatosPerfil.Opcional(datos.Ruc);
        var razon = DatosPerfil.Opcional(datos.RazonSocial);
        if (tipo is not ("INDEPENDIENTE" or "EMPRESA"))
            return (null, Fallo.TipoInvalido);
        if ((documento is null) != (numero is null)
            || documento is not (null or "DNI" or "CE" or "PASAPORTE") || numero?.Length > 12)
            return (null, Fallo.DocumentoInvalido);
        if (documento == "DNI" && (numero!.Length != 8 || !DatosPerfil.Digitos(numero)))
            return (null, Fallo.DniInvalido);
        if (ruc is not null && (ruc.Length != 11 || ruc[0] is not ('1' or '2') || !DatosPerfil.Digitos(ruc)))
            return (null, Fallo.RucInvalido);
        if (razon?.Length > 150 || (tipo == "EMPRESA" && (ruc is null || razon is null))
            || (tipo == "INDEPENDIENTE" && documento is null))
            return (null, Fallo.DatosIncompletos);

        try
        {
            if (crear)
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                db.Prestadores.Add(new Prestador
                {
                    CuentaId = id,
                    TipoPrestador = tipo,
                    TipoDocumento = documento,
                    NumeroDocumento = numero,
                    Ruc = ruc,
                    RazonSocial = razon
                });
                await db.SaveChangesAsync(ct);
                await Aceptaciones.Registrar(db, id, "VENDEDOR_TERMINOS", ct);
                await Aceptaciones.Registrar(db, id, "VENDEDOR_PUBLICACION", ct);
                await Aceptaciones.Registrar(db, id, "VENDEDOR_PEDIDOS", ct);
                await tx.CommitAsync(ct);
            }
            else
            {
                await db.Prestadores.Where(p => p.CuentaId == id && p.EstadoSolicitud == "APROBADO").ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.TipoPrestador, tipo)
                    .SetProperty(p => p.TipoDocumento, documento)
                    .SetProperty(p => p.NumeroDocumento, numero)
                    .SetProperty(p => p.Ruc, ruc)
                    .SetProperty(p => p.RazonSocial, razon), ct);
            }
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return (null, Fallo.Duplicado);
        }
        return (await Perfil(id, ct), null);
    }
}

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

    internal async Task<PerfilPrestador> Perfil(int id, CancellationToken ct)
    {
        var prestador = await db.Prestadores.AsNoTracking().SingleAsync(p => p.CuentaId == id, ct);
        return new PerfilPrestador(prestador.CuentaId, prestador.TipoPrestador, prestador.TipoDocumento,
            prestador.NumeroDocumento, prestador.Ruc, prestador.RazonSocial,
            new DateTimeOffset(DateTime.SpecifyKind(prestador.FechaAltaUtc, DateTimeKind.Utc)));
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
                await db.Prestadores.Where(p => p.CuentaId == id).ExecuteUpdateAsync(setters => setters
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

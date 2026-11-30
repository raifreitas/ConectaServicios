using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class DireccionesServicio(ReservasDb db)
{
    internal enum Fallo
    {
        DatosInvalidos,
        DistritoInexistente,
        NoEncontrada,
        ModificacionBloqueada,
        EliminacionBloqueada
    }

    private IQueryable<DireccionPropia> DireccionesDe(int cuentaId, int? direccionId = null) =>
        from d in db.Direcciones.AsNoTracking()
        join di in db.Distritos on d.DistritoId equals di.DistritoId
        join p in db.Provincias on di.ProvinciaId equals p.ProvinciaId
        join de in db.Departamentos on p.DepartamentoId equals de.DepartamentoId
        join c in db.Clientes on d.CuentaId equals (int?)c.CuentaId
        where d.CuentaId == cuentaId && (direccionId == null || d.DireccionId == direccionId)
        orderby d.DireccionId
        select new DireccionPropia(d.DireccionId, d.DistritoId, di.Nombre, p.ProvinciaId, p.Nombre,
            de.DepartamentoId, de.Nombre, d.Linea, d.Referencia, d.Latitud, d.Longitud,
            new DateTimeOffset(DateTime.SpecifyKind(d.FechaRegistroUtc, DateTimeKind.Utc)),
            c.DireccionPredeterminadaId == d.DireccionId);

    internal Task<List<DireccionPropia>> Listar(int cuentaId, CancellationToken ct) =>
        DireccionesDe(cuentaId).ToListAsync(ct);

    internal async Task<(DireccionPropia? Direccion, Fallo? Error)> Guardar(
        DireccionDatos datos, int cuentaId, int? direccionId, CancellationToken ct)
    {
        if (!DireccionesValidacion.Valida(datos)) return (null, Fallo.DatosInvalidos);
        if (!await db.Distritos.AnyAsync(d => d.DistritoId == datos.DistritoId, ct))
            return (null, Fallo.DistritoInexistente);

        var linea = datos.Linea.Trim();
        var referencia = DatosPerfil.Opcional(datos.Referencia);
        try
        {
            int id;
            if (direccionId is null)
            {
                var nueva = new Direccion
                {
                    CuentaId = cuentaId,
                    DistritoId = datos.DistritoId,
                    Linea = linea,
                    Referencia = referencia,
                    Latitud = datos.Latitud,
                    Longitud = datos.Longitud
                };
                db.Direcciones.Add(nueva);
                await db.SaveChangesAsync(ct);
                id = nueva.DireccionId;
            }
            else
            {
                var filas = await db.Direcciones
                    .Where(d => d.DireccionId == direccionId && d.CuentaId == cuentaId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(d => d.DistritoId, datos.DistritoId)
                        .SetProperty(d => d.Linea, linea)
                        .SetProperty(d => d.Referencia, referencia)
                        .SetProperty(d => d.Latitud, datos.Latitud)
                        .SetProperty(d => d.Longitud, datos.Longitud), ct);
                if (filas == 0) return (null, Fallo.NoEncontrada);
                id = direccionId.Value;
            }
            return (await DireccionesDe(cuentaId, id).SingleAsync(ct), null);
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 547 })
        {
            return (null, Fallo.ModificacionBloqueada);
        }
    }

    internal async Task<bool> Predeterminada(int id, int cuentaId, CancellationToken ct)
    {
        var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.Cliente SET DireccionPredeterminadaId={id}
            WHERE CuentaId={cuentaId} AND EXISTS
                (SELECT 1 FROM dbo.Direccion WHERE DireccionId={id} AND CuentaId={cuentaId})
            """, ct);
        return affected != 0;
    }

    internal async Task<Fallo?> Eliminar(int id, int cuentaId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Cliente SET DireccionPredeterminadaId=NULL
                WHERE CuentaId={cuentaId} AND DireccionPredeterminadaId={id}
                """, ct);
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE dbo.Direccion WHERE DireccionId={id} AND CuentaId={cuentaId}
                """, ct);
            if (affected == 0) return Fallo.NoEncontrada;
            await tx.CommitAsync(ct);
            return null;
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Fallo.EliminacionBloqueada;
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class ProfesionalesServicio(ReservasDb db)
{
    internal async Task<IResult> Listar(int negocioId, int cuentaId, CancellationToken ct)
    {
        if (!await Negocios.EsPropietario(db, negocioId, cuentaId, ct)) return Results.NotFound();
        var profesionales =
            from p in db.Profesionales.AsNoTracking()
            join c in db.Cuentas on p.CuentaId equals (int?)c.CuentaId into cuentas
            from c in cuentas.DefaultIfEmpty()
            where p.NegocioId == negocioId
            select new ProfesionalItem(p.ProfesionalId, p.NegocioId, p.CuentaId, (c!.Nombres ?? p.Nombres)!,
                (c.ApellidoPaterno ?? p.ApellidoPaterno)!, c.ApellidoMaterno ?? p.ApellidoMaterno, p.Activo);
        return Results.Ok(await profesionales.ToListAsync(ct));
    }

    internal async Task<IResult> Guardar(int negocioId, int? id, DatosProfesional datos, int cuentaId, CancellationToken ct)
    {
        var nombres = DatosPerfil.Opcional(datos.Nombres);
        var paterno = DatosPerfil.Opcional(datos.ApellidoPaterno);
        var materno = DatosPerfil.Opcional(datos.ApellidoMaterno);
        if (datos.CuentaId is <= 0 || (datos.CuentaId is null && !DatosPerfil.NombresValidos(nombres, paterno, materno))
            || (datos.CuentaId is not null && (nombres is not null || paterno is not null || materno is not null)))
            return Results.Problem("Indica una cuenta existente o los nombres y apellidos del profesional.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await Negocios.BloquearNegocio(db, negocioId, cuentaId, ct)) return Results.NotFound();
        if (datos.CuentaId is not null && !await db.Cuentas.AnyAsync(c => c.CuentaId == datos.CuentaId && c.Estado == "ACTIVA", ct))
            return Results.Problem("La cuenta indicada debe estar activa.", statusCode: 400);
        int result;
        if (id is null)
        {
            var profesional = new Profesional
            {
                NegocioId = negocioId,
                CuentaId = datos.CuentaId,
                Nombres = nombres,
                ApellidoPaterno = paterno,
                ApellidoMaterno = materno,
                Activo = datos.Activo
            };
            db.Profesionales.Add(profesional);
            await db.SaveChangesAsync(ct);
            result = profesional.ProfesionalId;
        }
        else
        {
            if (await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM dbo.Reserva r JOIN dbo.Turno t ON t.TurnoId=r.TurnoId
                JOIN dbo.Horario h ON h.HorarioId=t.HorarioId JOIN dbo.EstadoReserva e ON e.Codigo=r.Estado
                WHERE h.ProfesionalId={id} AND e.EsFinal=0
                """).SingleAsync(ct) > 0)
                return Results.Problem("Hay reservas comprometidas para este profesional.", statusCode: 409);
            var changed = await db.Profesionales.Where(p => p.ProfesionalId == id && p.NegocioId == negocioId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.CuentaId, datos.CuentaId)
                    .SetProperty(p => p.Nombres, nombres)
                    .SetProperty(p => p.ApellidoPaterno, paterno)
                    .SetProperty(p => p.ApellidoMaterno, materno)
                    .SetProperty(p => p.Activo, datos.Activo), ct);
            if (changed == 0) return Results.NotFound();
            result = id.Value;
        }
        await tx.CommitAsync(ct);
        return Results.Ok(new { ProfesionalId = result });
    }

    internal async Task<IResult> ServiciosDe(int negocioId, int id, int cuentaId, CancellationToken ct)
    {
        if (!await Negocios.EsPropietario(db, negocioId, cuentaId, ct)) return Results.NotFound();
        var servicios =
            from ps in db.ProfesionalesServicios.AsNoTracking()
            join p in db.Profesionales on ps.ProfesionalId equals p.ProfesionalId
            where p.NegocioId == negocioId && p.ProfesionalId == id
            select ps.ServicioId;
        return Results.Ok(await servicios.ToListAsync(ct));
    }

    internal async Task<IResult> CambiarServicio(int negocioId, int id, int servicioId, int cuentaId, bool quitar, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await Negocios.BloquearNegocio(db, negocioId, cuentaId, ct)) return Results.NotFound();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            IF NOT EXISTS(SELECT 1 FROM dbo.Profesional WHERE ProfesionalId={id} AND NegocioId={negocioId})
                OR NOT EXISTS(SELECT 1 FROM dbo.Servicio WHERE ServicioId={servicioId} AND NegocioId={negocioId})
                THROW 51006,N'Profesional o servicio inexistente en este negocio.',1;
            IF {quitar}=1
            BEGIN
                IF EXISTS(SELECT 1 FROM dbo.Reserva r JOIN dbo.Turno t ON t.TurnoId=r.TurnoId
                    JOIN dbo.Horario h ON h.HorarioId=t.HorarioId JOIN dbo.EstadoReserva e ON e.Codigo=r.Estado
                    WHERE h.ProfesionalId={id} AND r.ServicioId={servicioId} AND e.EsFinal=0)
                    THROW 51005,N'Hay reservas comprometidas con esta asignación.',1;
                DELETE dbo.ProfesionalServicio WHERE ProfesionalId={id} AND ServicioId={servicioId};
            END
            ELSE IF NOT EXISTS(SELECT 1 FROM dbo.ProfesionalServicio WHERE ProfesionalId={id} AND ServicioId={servicioId})
                INSERT dbo.ProfesionalServicio(ProfesionalId,ServicioId) VALUES ({id},{servicioId});
            """, ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }
}

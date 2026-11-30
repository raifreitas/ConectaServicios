using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class AgendaServicio(ReservasDb db)
{
    internal async Task<IResult> Listar(int negocioId, int cuentaId, CancellationToken ct)
    {
        if (!await AccesoNegocio.Puede(db, negocioId, cuentaId, AccesoNegocio.Agenda, ct)) return Results.NotFound();
        var horarios =
            from h in db.Horarios.AsNoTracking()
            join p in db.Profesionales on h.ProfesionalId equals p.ProfesionalId
            where p.NegocioId == negocioId
            select new HorarioItem(h.HorarioId, h.ProfesionalId, h.SedeId, h.DiaSemana,
                h.HoraInicio, h.HoraFin, h.VigenciaDesde, h.VigenciaHasta);
        return Results.Ok(await horarios.ToListAsync(ct));
    }

    internal async Task<IResult> Guardar(int negocioId, int? id, DatosHorario datos, int cuentaId, CancellationToken ct)
    {
        if (datos.DiaSemana is < 1 or > 7 || datos.HoraInicio >= datos.HoraFin || datos.VigenciaHasta < datos.VigenciaDesde)
            return Results.Problem("Revisa el día (lunes 1 a domingo 7), horas y vigencia.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await AccesoNegocio.BloquearAgenda(db, negocioId, cuentaId, ct)) return Results.NotFound();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            IF NOT EXISTS(SELECT 1 FROM dbo.Profesional WHERE ProfesionalId={datos.ProfesionalId} AND NegocioId={negocioId} AND Activo=1)
                OR NOT EXISTS(SELECT 1 FROM dbo.Sede WHERE SedeId={datos.SedeId} AND NegocioId={negocioId} AND Activa=1)
                THROW 51008,N'El profesional y la sede deben estar activos en el negocio.',1;
            IF EXISTS(SELECT 1 FROM dbo.Horario WITH(UPDLOCK,HOLDLOCK)
                WHERE ProfesionalId={datos.ProfesionalId} AND DiaSemana={datos.DiaSemana} AND ({id} IS NULL OR HorarioId<>{id})
                    AND HoraInicio<{datos.HoraFin} AND HoraFin>{datos.HoraInicio}
                    AND VigenciaDesde<=COALESCE({datos.VigenciaHasta},CONVERT(date,'99991231'))
                    AND COALESCE(VigenciaHasta,CONVERT(date,'99991231'))>={datos.VigenciaDesde})
                THROW 51005,N'El profesional ya tiene horario en ese intervalo y vigencia.',1;
            """, ct);
        int result;
        if (id is null)
            result = await Negocios.Escalar<int>(db, $"""
                INSERT dbo.Horario(ProfesionalId,SedeId,DiaSemana,HoraInicio,HoraFin,VigenciaDesde,VigenciaHasta)
                VALUES ({datos.ProfesionalId},{datos.SedeId},{datos.DiaSemana},{datos.HoraInicio},{datos.HoraFin},{datos.VigenciaDesde},{datos.VigenciaHasta});
                SELECT CONVERT(int,SCOPE_IDENTITY());
                """, ct);
        else
        {
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE h SET ProfesionalId={datos.ProfesionalId},SedeId={datos.SedeId},DiaSemana={datos.DiaSemana},
                    HoraInicio={datos.HoraInicio},HoraFin={datos.HoraFin},VigenciaDesde={datos.VigenciaDesde},VigenciaHasta={datos.VigenciaHasta}
                FROM dbo.Horario h JOIN dbo.Profesional p ON p.ProfesionalId=h.ProfesionalId
                WHERE h.HorarioId={id} AND p.NegocioId={negocioId}
                """, ct);
            if (changed == 0) return Results.NotFound();
            result = id.Value;
        }
        await tx.CommitAsync(ct);
        return Results.Ok(new { HorarioId = result });
    }

    internal async Task<IResult> Generar(int negocioId, int id, GenerarTurnos datos, int cuentaId, CancellationToken ct)
    {
        if (datos.Hasta.Year >= 9999 || datos.Hasta < datos.Desde || datos.Hasta.DayNumber - datos.Desde.DayNumber > 31)
            return Results.Problem("Selecciona un rango de hasta 32 días.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await AccesoNegocio.BloquearAgenda(db, negocioId, cuentaId, ct)) return Results.NotFound();
        var horario = await db.Database.SqlQuery<ContextoHorario>($"""
            SELECT h.ProfesionalId,h.DiaSemana,h.HoraInicio,h.HoraFin,h.VigenciaDesde,h.VigenciaHasta,s.DuracionMinutos
            FROM dbo.Horario h JOIN dbo.Profesional p ON p.ProfesionalId=h.ProfesionalId
            JOIN dbo.ProfesionalServicio ps ON ps.ProfesionalId=p.ProfesionalId
            JOIN dbo.Servicio s ON s.ServicioId=ps.ServicioId
            JOIN dbo.Sede sede ON sede.SedeId=h.SedeId
            WHERE h.HorarioId={id} AND p.NegocioId={negocioId} AND s.NegocioId={negocioId}
                AND s.ServicioId={datos.ServicioId} AND s.Activo=1 AND p.Activo=1 AND sede.Activa=1
            """).SingleOrDefaultAsync(ct);
        if (horario is null) return Results.NotFound();
        int creados = 0;
        for (var dia = datos.Desde; dia <= datos.Hasta; dia = dia.AddDays(1))
        {
            if (dia < horario.VigenciaDesde || dia > horario.VigenciaHasta || ((int)dia.DayOfWeek + 6) % 7 + 1 != horario.DiaSemana) continue;
            var inicio = dia.ToDateTime(horario.HoraInicio);
            var cierre = dia.ToDateTime(horario.HoraFin);
            for (; inicio.AddMinutes(horario.DuracionMinutos) <= cierre; inicio = inicio.AddMinutes(horario.DuracionMinutos))
            {
                // Los horarios son locales de Perú y los turnos se almacenan en UTC.
                var utc = new DateTimeOffset(inicio, TimeSpan.FromHours(-5)).UtcDateTime;
                if (utc <= DateTime.UtcNow) continue;
                var fin = utc.AddMinutes(horario.DuracionMinutos);
                creados += await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT dbo.Turno(HorarioId,FechaHoraInicioUtc,FechaHoraFinUtc)
                    SELECT {id},{utc},{fin} WHERE NOT EXISTS (
                        SELECT 1 FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
                        WHERE h.ProfesionalId={horario.ProfesionalId} AND t.FechaHoraInicioUtc<{fin} AND t.FechaHoraFinUtc>{utc})
                    """, ct);
            }
        }
        await tx.CommitAsync(ct);
        return Results.Ok(new { Creados = creados });
    }

    internal async Task<IResult> Bloquear(int negocioId, int id, BloquearTurno datos, int cuentaId, CancellationToken ct)
    {
        var motivo = DatosPerfil.Opcional(datos.Motivo);
        if (motivo?.Length > 200) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await AccesoNegocio.BloquearAgenda(db, negocioId, cuentaId, ct)) return Results.NotFound();
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE t SET MotivoBloqueo={motivo} FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
            JOIN dbo.Profesional p ON p.ProfesionalId=h.ProfesionalId WHERE t.TurnoId={id} AND p.NegocioId={negocioId}
            """, ct);
        await tx.CommitAsync(ct);
        return changed == 0 ? Results.NotFound() : Results.NoContent();
    }

    internal async Task<IResult> Consultar(int id, int? profesionalId, CancellationToken ct)
    {
        var turnos = await db.Database.SqlQuery<TurnoAgenda>($"""
            SELECT TOP(500) t.TurnoId,p.ProfesionalId,
                CONCAT_WS(N' ',COALESCE(c.Nombres,p.Nombres),COALESCE(c.ApellidoPaterno,p.ApellidoPaterno)) AS Profesional,
                sd.Nombre AS Sede,d.Linea AS Direccion,TODATETIMEOFFSET(t.FechaHoraInicioUtc,'+00:00') AS InicioUtc,
                TODATETIMEOFFSET(t.FechaHoraFinUtc,'+00:00') AS FinUtc,
                CASE WHEN t.MotivoBloqueo IS NOT NULL THEN 'BLOQUEADO' ELSE COALESCE(r.Estado,'LIBRE') END AS Estado
            FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
            JOIN dbo.Profesional p ON p.ProfesionalId=h.ProfesionalId LEFT JOIN dbo.Cuenta c ON c.CuentaId=p.CuentaId
            JOIN dbo.ProfesionalServicio ps ON ps.ProfesionalId=p.ProfesionalId
            JOIN dbo.Servicio s ON s.ServicioId=ps.ServicioId AND s.NegocioId=p.NegocioId
            JOIN dbo.Sede sd ON sd.SedeId=h.SedeId AND sd.NegocioId=s.NegocioId
            JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
            JOIN dbo.Negocio n ON n.NegocioId=s.NegocioId JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId
            LEFT JOIN dbo.Reserva r ON r.TurnoId=t.TurnoId AND r.Estado IN ('PENDIENTE','CONFIRMADA','ATENDIDA')
            WHERE s.ServicioId={id} AND s.Activo=1 AND p.Activo=1 AND sd.Activa=1 AND n.Estado='ACTIVO'
                AND titular.Estado='ACTIVA' AND (c.CuentaId IS NULL OR c.Estado='ACTIVA') AND d.DistritoId='160101'
                AND ({profesionalId} IS NULL OR p.ProfesionalId={profesionalId})
                AND t.FechaHoraInicioUtc>SYSUTCDATETIME()
                AND DATEADD(minute,s.DuracionMinutos,t.FechaHoraInicioUtc)=t.FechaHoraFinUtc
            ORDER BY t.FechaHoraInicioUtc,t.TurnoId
            """).ToListAsync(ct);
        return Results.Ok(turnos);
    }
}

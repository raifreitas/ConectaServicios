using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class ReservasServicio(ReservasDb db)
{
    private const string Consulta = """
        SELECT r.ReservaId, r.TurnoId, r.ServicioId, p.ProfesionalId, s.Nombre AS Servicio,
               CONCAT_WS(N' ', COALESCE(cp.Nombres, p.Nombres), COALESCE(cp.ApellidoPaterno, p.ApellidoPaterno),
                         COALESCE(cp.ApellidoMaterno, p.ApellidoMaterno)) AS Profesional,
               sd.Nombre AS Sede, TODATETIMEOFFSET(t.FechaHoraInicioUtc, '+00:00') AS InicioUtc, r.PrecioAcordado, r.Estado,
               r.Version,rd.DireccionId,CASE WHEN rd.ReservaId IS NULL THEN 'EN_LOCAL' ELSE 'DOMICILIO' END AS Modalidad
        FROM dbo.Reserva r
        JOIN dbo.Servicio s ON s.ServicioId = r.ServicioId
        JOIN dbo.Turno t ON t.TurnoId = r.TurnoId
        JOIN dbo.Horario h ON h.HorarioId = t.HorarioId
        JOIN dbo.Profesional p ON p.ProfesionalId = h.ProfesionalId
        LEFT JOIN dbo.Cuenta cp ON cp.CuentaId = p.CuentaId
        JOIN dbo.Sede sd ON sd.SedeId = h.SedeId
        LEFT JOIN dbo.ReservaDomicilio rd ON rd.ReservaId=r.ReservaId
        """;

    internal async Task<IResult> Listar(int cliente, CancellationToken ct)
    {
        var filas = await db.Database.SqlQueryRaw<ReservaCliente>(Consulta + "\nWHERE r.ClienteId=@cliente ORDER BY t.FechaHoraInicioUtc DESC, r.ReservaId DESC",
            new SqlParameter("@cliente", cliente)).AsNoTracking().ToListAsync(ct);
        return Results.Ok(filas);
    }

    private static async Task<ReservaCliente?> Buscar(ReservasDb db, int cliente, int id, CancellationToken ct)
    {
        return await db.Database.SqlQueryRaw<ReservaCliente>(Consulta + "\nWHERE r.ClienteId=@cliente AND r.ReservaId = @id",
            new SqlParameter("@cliente", cliente), new SqlParameter("@id", id)).AsNoTracking().SingleOrDefaultAsync(ct);
    }

    internal async Task<IResult> Detalle(int id, int cliente, CancellationToken ct)
    {
        var fila = await Buscar(db, cliente, id, ct);
        return fila is null ? Results.Problem("No se encontró la reserva.", statusCode: 404) : Results.Ok(fila);
    }

    internal async Task<IResult> Crear(NuevaReserva datos, int cliente, CancellationToken ct)
    {
        if (datos.TurnoId <= 0 || datos.ServicioId <= 0 || datos.DireccionId is <= 0)
            return Results.Problem("Selecciona un servicio y un turno.", statusCode: 400);
        if (datos.DireccionId is not null && await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Direccion WHERE DireccionId={datos.DireccionId} AND CuentaId={cliente}
            """).SingleAsync(ct) != 1) return Results.NotFound();
        const string guardar = """
            DECLARE @nueva TABLE (ReservaId int);
            INSERT INTO dbo.Reserva(TurnoId, ClienteId, ServicioId, PrecioAcordado)
            OUTPUT inserted.ReservaId INTO @nueva
            SELECT t.TurnoId, @cliente, s.ServicioId, s.Precio
            """ + "\n" + Catalogo.DesdeTurnosDisponibles + """

              AND t.TurnoId = @turno;
            SELECT @id = ReservaId FROM @nueva;
            """;
        var id = new SqlParameter("@id", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (await CompraNegocio.Vinculada(db, cliente, null, datos.ServicioId, ct))
                return CompraNegocio.Prohibida();
            // El índice filtrado arbitra la ocupación y conserva reservas canceladas y rechazadas.
            await db.Database.ExecuteSqlRawAsync(guardar, [new SqlParameter("@servicio", datos.ServicioId),
                new SqlParameter("@turno", datos.TurnoId), new SqlParameter("@cliente", cliente), id], ct);
            if (id.Value is not int nuevoId) return SinDisponibilidad();
            if (datos.DireccionId is not null)
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT dbo.ReservaDomicilio(ReservaId,DireccionId) VALUES ({nuevoId},{datos.DireccionId})
                    """, ct);
            await tx.CommitAsync(ct);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627 or 51001 or 51002 or 1205)
        {
            return SinDisponibilidad();
        }
        if (id.Value is not int reservaId) return SinDisponibilidad();
        var reserva = await Buscar(db, cliente, reservaId, ct);
        return Results.Created($"/api/reservas/{reservaId}", reserva);
    }

    private static IResult SinDisponibilidad() =>
        Results.Problem("El turno ya no está disponible para este servicio. Actualiza los horarios.", statusCode: 409);

    internal async Task<IResult> DelNegocio(int negocioId, int cuenta, CancellationToken ct)
    {
        if (!await AccesoNegocio.Puede(db, negocioId, cuenta, AccesoNegocio.Reservas, ct)) return Results.NotFound();
        return Results.Ok(await db.Database.SqlQueryRaw<ReservaCliente>(Consulta + "\nWHERE s.NegocioId=@negocio ORDER BY r.ReservaId DESC",
            new SqlParameter("@negocio", negocioId)).AsNoTracking().ToListAsync(ct));
    }

    private static Task<ReservaControl?> Control(ReservasDb db, int id, CancellationToken ct) =>
        db.Database.SqlQuery<ReservaControl>($"""
            SELECT r.ClienteId,n.PrestadorId,n.NegocioId,r.Estado,r.Version,t.FechaHoraInicioUtc AS InicioUtc
            FROM dbo.Reserva r WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Servicio s ON s.ServicioId=r.ServicioId
            JOIN dbo.Negocio n ON n.NegocioId=s.NegocioId JOIN dbo.Turno t ON t.TurnoId=r.TurnoId
            WHERE r.ReservaId={id}
            """).SingleOrDefaultAsync(ct);

    internal async Task<IResult> CambiarEstado(int id, CambioReserva datos, int cuenta, CancellationToken ct)
    {
        var estado = datos.Estado?.Trim().ToUpperInvariant();
        var motivo = DatosPerfil.Opcional(datos.Motivo);
        if (datos.Version is null || datos.Version.Length != 8 || motivo?.Length > 200
            || estado is not ("CONFIRMADA" or "RECHAZADA" or "CANCELADA" or "ATENDIDA"))
            return Results.Problem("Indica estado válido, versión y motivo de hasta 200 caracteres.", statusCode: 400);
        if (estado is "RECHAZADA" or "CANCELADA" && motivo is null)
            return Results.Problem("Indica el motivo del rechazo o cancelación.", statusCode: 400);
        int cliente;
        var limpiarContexto = false;
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var actual = await Control(db, id, ct);
                if (actual is null) return Results.NotFound();
                var gestor = await AccesoNegocio.Puede(db, actual.NegocioId, cuenta, AccesoNegocio.Reservas, ct);
                if (actual.ClienteId != cuenta && !gestor) return Results.NotFound();
                if (estado != "CANCELADA" && !gestor) return Results.Forbid();
                if (!actual.Version.SequenceEqual(datos.Version))
                    return Results.Problem("La reserva cambió. Consulta su versión actual.", statusCode: 409);
                var permitido = (actual.Estado == "PENDIENTE" && estado is "CONFIRMADA" or "RECHAZADA")
                    || (actual.Estado is "PENDIENTE" or "CONFIRMADA" && estado == "CANCELADA")
                    || (actual.Estado == "CONFIRMADA" && estado == "ATENDIDA");
                if (!permitido || (estado == "ATENDIDA" && actual.InicioUtc > DateTime.UtcNow))
                    return Results.Problem("El estado o la hora de la reserva impiden esta operación.", statusCode: 409);

                limpiarContexto = true;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    EXEC sys.sp_set_session_context @key=N'CuentaId',@value={cuenta};
                    EXEC sys.sp_set_session_context @key=N'Motivo',@value={motivo};
                    UPDATE dbo.Reserva SET Estado={estado} WHERE ReservaId={id};
                    """, ct);
                await tx.CommitAsync(ct);
                cliente = actual.ClienteId;
            }
            finally
            {
                // La transacción ya se dispuso. La apertura explícita conserva la sesión para la limpieza.
                if (limpiarContexto && db.Database.GetDbConnection().State == ConnectionState.Open)
                    await db.Database.ExecuteSqlRawAsync("""
                        EXEC sys.sp_set_session_context @key=N'CuentaId',@value=NULL;
                        EXEC sys.sp_set_session_context @key=N'Motivo',@value=NULL;
                        """, CancellationToken.None);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
        return Results.Ok(await Buscar(db, cliente, id, ct));
    }

    internal async Task<IResult> Historial(int id, int cuenta, CancellationToken ct)
    {
        var actual = await Control(db, id, ct);
        if (actual is null) return Results.NotFound();
        var gestor = await AccesoNegocio.Puede(db, actual.NegocioId, cuenta, AccesoNegocio.Reservas, ct);
        if (actual.ClienteId != cuenta && !gestor) return Results.NotFound();
        var historial = await db.HistorialesEstadoReserva.AsNoTracking()
            .Where(h => h.ReservaId == id)
            .OrderBy(h => h.HistorialId)
            .Select(h => new EventoReserva(h.HistorialId, h.Estado, h.CuentaId,
                new DateTimeOffset(DateTime.SpecifyKind(h.FechaCambioUtc, DateTimeKind.Utc)), h.Motivo))
            .ToListAsync(ct);
        return Results.Ok(historial);
    }
}

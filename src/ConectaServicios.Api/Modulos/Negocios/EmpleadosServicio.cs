using System.Data;
using Microsoft.EntityFrameworkCore;
namespace ConectaServicios.Api;

internal sealed class EmpleadosServicio(ReservasDb db)
{
    private IQueryable<EmpleadoItem> Equipo(int negocioId, int? cuentaId = null) =>
        from e in db.EmpleadosNegocio.AsNoTracking()
        join c in db.Cuentas on e.CuentaId equals c.CuentaId
        where e.NegocioId == negocioId && (cuentaId == null || e.CuentaId == cuentaId)
        orderby c.Nombres, c.CuentaId
        select new EmpleadoItem(c.CuentaId, c.Nombres, c.ApellidoPaterno, c.Correo, e.Rol, e.Activo);

    internal async Task<IResult> Listar(int negocioId, int actor, CancellationToken ct)
    {
        if (!await Negocios.EsPropietario(db, negocioId, actor, ct)) return Results.NotFound();
        return Results.Ok(await Equipo(negocioId).ToListAsync(ct));
    }

    internal async Task<IResult> Agregar(int negocioId, AltaEmpleado datos, int actor, CancellationToken ct)
    {
        var correo = datos.Correo?.Trim().ToLowerInvariant();
        var rol = EmpleadosValidacion.Rol(datos.Rol);
        if (!DatosPerfil.CorreoValido(correo) || rol is null)
            return Results.Problem("Indica un correo válido y un rol: RECEPCIONISTA, PEDIDOS o ENCARGADO.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await Negocios.BloquearNegocio(db, negocioId, actor, ct)) return Results.NotFound();
        var cuenta = await db.Cuentas.SingleOrDefaultAsync(c => c.Correo == correo && c.Estado == "ACTIVA", ct);
        if (cuenta is null) return Results.Problem("El empleado debe tener una cuenta activa registrada.", statusCode: 400);
        if (cuenta.CuentaId == actor) return Results.Problem("El propietario ya administra su negocio.", statusCode: 400);
        if (await db.EmpleadosNegocio.AnyAsync(e => e.NegocioId == negocioId && e.CuentaId == cuenta.CuentaId, ct))
            return Results.Problem("La cuenta ya está vinculada; edita su rol o reactívala.", statusCode: 409);
        var empleado = new EmpleadoNegocio { NegocioId = negocioId, CuentaId = cuenta.CuentaId, Rol = rol, Activo = true };
        db.EmpleadosNegocio.Add(empleado);
        await db.SaveChangesAsync(ct);
        Registrar(empleado, actor);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Created($"/api/negocios/{negocioId}/empleados", await Equipo(negocioId, cuenta.CuentaId).SingleAsync(ct));
    }

    internal async Task<IResult> Cambiar(int negocioId, int cuentaId, CambioEmpleado? datos, int actor, CancellationToken ct)
    {
        var rol = datos is null ? null : EmpleadosValidacion.Rol(datos.Rol);
        if (datos is not null && rol is null) return Results.Problem("Rol de empleado no válido.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await Negocios.BloquearNegocio(db, negocioId, actor, ct)) return Results.NotFound();
        var empleado = await db.EmpleadosNegocio.SingleOrDefaultAsync(e => e.NegocioId == negocioId && e.CuentaId == cuentaId, ct);
        if (empleado is null) return Results.NotFound();
        var activo = datos?.Activo ?? false;
        if (activo && !await db.Cuentas.AnyAsync(c => c.CuentaId == cuentaId && c.Estado == "ACTIVA", ct))
            return Results.Problem("La cuenta del empleado debe estar activa.", statusCode: 400);
        rol ??= empleado.Rol;
        if (empleado.Activo != activo || empleado.Rol != rol)
        {
            empleado.Rol = rol;
            empleado.Activo = activo;
            Registrar(empleado, actor);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return datos is null ? Results.NoContent() : Results.Ok(await Equipo(negocioId, cuentaId).SingleAsync(ct));
    }

    private void Registrar(EmpleadoNegocio empleado, int actor) => db.HistorialesEmpleadoNegocio.Add(new HistorialEmpleadoNegocio
    {
        NegocioId = empleado.NegocioId, EmpleadoId = empleado.CuentaId, ActorId = actor,
        Rol = empleado.Rol, Activo = empleado.Activo
    });

    internal async Task<IResult> Historial(int negocioId, int actor, CancellationToken ct)
    {
        if (!await Negocios.EsPropietario(db, negocioId, actor, ct)) return Results.NotFound();
        return Results.Ok(await db.HistorialesEmpleadoNegocio.AsNoTracking().Where(e => e.NegocioId == negocioId)
            .OrderByDescending(e => e.HistorialId).Take(200)
            .Select(e => new { e.HistorialId, e.EmpleadoId, e.ActorId, e.Rol, e.Activo,
                FechaCambioUtc = new DateTimeOffset(DateTime.SpecifyKind(e.FechaCambioUtc, DateTimeKind.Utc)) }).ToListAsync(ct));
    }

    internal async Task<IResult> MisNegocios(int cuentaId, CancellationToken ct) => Results.Ok(await (
        from e in db.EmpleadosNegocio.AsNoTracking()
        join n in db.Negocios on e.NegocioId equals n.NegocioId
        join titular in db.Cuentas on n.PrestadorId equals titular.CuentaId
        where e.CuentaId == cuentaId && e.Activo && n.Estado == "ACTIVO" && titular.Estado == "ACTIVA"
        orderby n.NombreComercial, n.NegocioId
        select new NegocioColaborador(n.NegocioId, n.NombreComercial, e.Rol,
            e.Rol == "RECEPCIONISTA" || e.Rol == "ENCARGADO", e.Rol == "RECEPCIONISTA" || e.Rol == "ENCARGADO",
            e.Rol == "PEDIDOS" || e.Rol == "ENCARGADO")).ToListAsync(ct));

    // Datos mínimos para seleccionar profesional/sede/servicio al gestionar la agenda.
    internal async Task<IResult> ContextoAgenda(int negocioId, int cuentaId, CancellationToken ct)
    {
        if (!await AccesoNegocio.Puede(db, negocioId, cuentaId, AccesoNegocio.Agenda, ct)) return Results.NotFound();
        var sedes = await db.Sedes.AsNoTracking().Where(s => s.NegocioId == negocioId && s.Activa)
            .Select(s => new { s.SedeId, s.Nombre }).ToListAsync(ct);
        var profesionales = await (from p in db.Profesionales.AsNoTracking()
            join c in db.Cuentas on p.CuentaId equals (int?)c.CuentaId into cuentas
            from c in cuentas.DefaultIfEmpty()
            where p.NegocioId == negocioId && p.Activo
            select new { p.ProfesionalId, Nombres = c == null ? p.Nombres : c.Nombres,
                ApellidoPaterno = c == null ? p.ApellidoPaterno : c.ApellidoPaterno }).ToListAsync(ct);
        var servicios = await db.Servicios.AsNoTracking().Where(s => s.NegocioId == negocioId && s.Activo)
            .Select(s => new { s.ServicioId, s.Nombre, s.DuracionMinutos }).ToListAsync(ct);
        var asignaciones = await db.ProfesionalesServicios.AsNoTracking()
            .Where(a => db.Profesionales.Any(p => p.ProfesionalId == a.ProfesionalId && p.NegocioId == negocioId))
            .Select(a => new { a.ProfesionalId, a.ServicioId }).ToListAsync(ct);
        return Results.Ok(new { Sedes = sedes, Profesionales = profesionales, Servicios = servicios, Asignaciones = asignaciones });
    }
}

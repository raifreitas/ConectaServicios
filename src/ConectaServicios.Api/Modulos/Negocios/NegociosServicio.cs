using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class NegociosServicio(ReservasDb db)
{
    private IQueryable<NegocioPropio> NegociosDe(int prestadorId, int? id = null) =>
        db.Negocios.AsNoTracking()
            .Where(n => n.PrestadorId == prestadorId && (id == null || n.NegocioId == id))
            .OrderBy(n => n.NegocioId)
            .Select(n => new NegocioPropio(n.NegocioId, n.NombreComercial, n.Descripcion, n.Estado,
                db.Sedes.Count(s => s.NegocioId == n.NegocioId && s.Activa)));

    internal async Task<IResult> Listar(int prestadorId, CancellationToken ct) =>
        Results.Ok(await NegociosDe(prestadorId).ToListAsync(ct));

    internal async Task<IResult> Consultar(int id, int prestadorId, CancellationToken ct)
    {
        var negocio = await NegociosDe(prestadorId, id).SingleOrDefaultAsync(ct);
        return negocio is null ? Results.NotFound() : Results.Ok(negocio);
    }

    internal async Task<IResult> Crear(CrearNegocio datos, int prestadorId, CancellationToken ct)
    {
        var nombre = datos.NombreComercial?.Trim();
        var descripcion = DatosPerfil.Opcional(datos.Descripcion);
        var error = NegociosValidacion.ValidarNegocio(nombre, descripcion);
        if (error is not null) return error;
        if (datos.PrimeraSede is null || !datos.PrimeraSede.Activa)
            return Results.Problem("La primera sede debe crearse activa.", statusCode: 400);
        error = await ValidarSede(datos.PrimeraSede with { EsPrincipal = true }, db, ct);
        if (error is not null) return error;

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var negocioId = await Negocios.Escalar<int>(db, $"""
                INSERT dbo.Negocio(PrestadorId,NombreComercial,Descripcion)
                VALUES ({prestadorId},{nombre},{descripcion});
                SELECT CONVERT(int,SCOPE_IDENTITY());
                """, ct);
            await InsertarSede(db, negocioId, datos.PrimeraSede with { EsPrincipal = true }, ct);
            await tx.CommitAsync(ct);
            var negocio = await NegociosDe(prestadorId, negocioId).SingleAsync(ct);
            return Results.Created($"/api/negocios/{negocioId}", negocio);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Results.Problem("Ya existe un negocio con ese nombre comercial.", statusCode: 409);
        }
    }

    internal async Task<IResult> Editar(int id, EditarNegocio datos, int prestadorId, CancellationToken ct)
    {
        var nombre = datos.NombreComercial?.Trim();
        var descripcion = DatosPerfil.Opcional(datos.Descripcion);
        var estado = datos.Estado?.Trim().ToUpperInvariant();
        var error = NegociosValidacion.ValidarNegocio(nombre, descripcion);
        if (error is not null) return error;
        if (estado is not ("ACTIVO" or "SUSPENDIDO" or "CERRADO"))
            return Results.Problem("El estado debe ser ACTIVO, SUSPENDIDO o CERRADO.", statusCode: 400);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await Negocios.BloquearNegocio(db, id, prestadorId, ct)) return Results.NotFound();
            if (estado == "ACTIVO" && await ContarSedesActivas(db, id, null, ct) == 0)
                return Results.Problem("Un negocio activo debe tener al menos una sede activa.", statusCode: 409);
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Negocio SET NombreComercial={nombre},Descripcion={descripcion},Estado={estado}
                WHERE NegocioId={id} AND PrestadorId={prestadorId}
                """, ct);
            if (affected == 0) return Results.NotFound();
            await tx.CommitAsync(ct);
            return Results.Ok(await NegociosDe(prestadorId, id).SingleAsync(ct));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Results.Problem("Ya existe un negocio con ese nombre comercial.", statusCode: 409);
        }
    }

    internal async Task<IResult> ListarSedes(int id, int prestadorId, CancellationToken ct)
    {
        if (!await Negocios.EsPropietario(db, id, prestadorId, ct)) return Results.NotFound();
        return Results.Ok(await SedesDe(id).ToListAsync(ct));
    }

    internal async Task<IResult> CrearSede(int id, DatosSede datos, int prestadorId, CancellationToken ct)
    {
        var error = await ValidarSede(datos, db, ct);
        if (error is not null) return error;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await Negocios.BloquearNegocio(db, id, prestadorId, ct)) return Results.NotFound();
            if (datos.EsPrincipal)
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Sede SET EsPrincipal=0 WHERE NegocioId={id} AND EsPrincipal=1", ct);
            var sedeId = await InsertarSede(db, id, datos, ct);
            await tx.CommitAsync(ct);
            return Results.Created($"/api/negocios/{id}/sedes/{sedeId}", await SedesDe(id, sedeId).SingleAsync(ct));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Results.Problem("El nombre de sede ya existe o ya hay una sede principal.", statusCode: 409);
        }
    }

    internal async Task<IResult> EditarSede(int id, int sedeId, DatosSede datos, int prestadorId,
        CancellationToken ct)
    {
        var error = await ValidarSede(datos, db, ct);
        if (error is not null) return error;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await Negocios.BloquearNegocio(db, id, prestadorId, ct)) return Results.NotFound();
            var sede = await db.Database.SqlQuery<SedeEstado>($"""
                SELECT sd.SedeId,sd.Activa FROM dbo.Sede sd WITH (UPDLOCK,HOLDLOCK)
                WHERE sd.SedeId={sedeId} AND sd.NegocioId={id}
                """).SingleOrDefaultAsync(ct);
            if (sede is null) return Results.NotFound();
            if (sede.Activa && !datos.Activa)
            {
                var negocioActivo = await db.Database.SqlQuery<int>($"SELECT CASE WHEN Estado='ACTIVO' THEN 1 ELSE 0 END AS Value FROM dbo.Negocio WHERE NegocioId={id}").SingleAsync(ct);
                if (negocioActivo == 1 && await ContarSedesActivas(db, id, sedeId, ct) == 0)
                    return Results.Problem("No se puede desactivar la última sede activa de un negocio activo.", statusCode: 409);
            }
            if (datos.EsPrincipal)
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Sede SET EsPrincipal=0 WHERE NegocioId={id} AND EsPrincipal=1 AND SedeId<>{sedeId}", ct);
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE sd SET Nombre={datos.Nombre.Trim()},Telefono={Telefono(datos.Telefono)},EsPrincipal={datos.EsPrincipal},
                    OfreceDelivery={datos.OfreceDelivery},Activa={datos.Activa}
                FROM dbo.Sede sd JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
                WHERE sd.SedeId={sedeId} AND sd.NegocioId={id} AND d.CuentaId IS NULL;
                UPDATE d SET DistritoId={datos.DistritoId},Linea={datos.Linea.Trim()},Referencia={DatosPerfil.Opcional(datos.Referencia)},
                    Latitud={datos.Latitud},Longitud={datos.Longitud}
                FROM dbo.Direccion d JOIN dbo.Sede sd ON sd.DireccionId=d.DireccionId
                WHERE sd.SedeId={sedeId} AND sd.NegocioId={id} AND d.CuentaId IS NULL
                """, ct);
            if (changed == 0) return Results.NotFound();
            await tx.CommitAsync(ct);
            return Results.Ok(await SedesDe(id, sedeId).SingleAsync(ct));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Results.Problem("El nombre de sede ya existe o ya hay una sede principal.", statusCode: 409);
        }
    }

    private static async Task<int> InsertarSede(ReservasDb db, int negocioId, DatosSede datos, CancellationToken ct)
    {
        var direccionId = await Negocios.Escalar<int>(db, $"""
            INSERT dbo.Direccion(DistritoId,Linea,Referencia,Latitud,Longitud)
            VALUES ({datos.DistritoId},{datos.Linea.Trim()},{DatosPerfil.Opcional(datos.Referencia)},{datos.Latitud},{datos.Longitud});
            SELECT CONVERT(int,SCOPE_IDENTITY());
            """, ct);
        return await Negocios.Escalar<int>(db, $"""
            INSERT dbo.Sede(NegocioId,DireccionId,Nombre,Telefono,EsPrincipal,OfreceDelivery,Activa)
            VALUES ({negocioId},{direccionId},{datos.Nombre.Trim()},{Telefono(datos.Telefono)},{datos.EsPrincipal},{datos.OfreceDelivery},{datos.Activa});
            SELECT CONVERT(int,SCOPE_IDENTITY());
            """, ct);
    }

    private IQueryable<SedePropia> SedesDe(int negocioId, int? sedeId = null) =>
        from sd in db.Sedes.AsNoTracking()
        join d in db.Direcciones on sd.DireccionId equals d.DireccionId
        join di in db.Distritos on d.DistritoId equals di.DistritoId
        join p in db.Provincias on di.ProvinciaId equals p.ProvinciaId
        join de in db.Departamentos on p.DepartamentoId equals de.DepartamentoId
        where sd.NegocioId == negocioId && (sedeId == null || sd.SedeId == sedeId)
        orderby sd.SedeId
        select new SedePropia(sd.SedeId, sd.NegocioId, sd.Nombre, sd.Telefono, sd.EsPrincipal,
            sd.OfreceDelivery, sd.Activa, d.DireccionId, d.DistritoId, di.Nombre, p.ProvinciaId, p.Nombre,
            de.DepartamentoId, de.Nombre, d.Linea, d.Referencia, d.Latitud, d.Longitud);

    private static Task<int> ContarSedesActivas(ReservasDb db, int negocioId, int? excluirSedeId, CancellationToken ct) =>
        db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Sede WITH (UPDLOCK,HOLDLOCK)
            WHERE NegocioId={negocioId} AND Activa=1 AND ({excluirSedeId} IS NULL OR SedeId<>{excluirSedeId})
            """).SingleAsync(ct);

    private static async Task<IResult?> ValidarSede(DatosSede? datos, ReservasDb db, CancellationToken ct)
    {
        var error = SedesValidacion.Validar(datos);
        if (error is not null) return error;
        var distritoExiste = await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM dbo.Distrito WHERE DistritoId={datos!.DistritoId}").SingleAsync(ct);
        return distritoExiste == 1 ? null : Results.Problem("El distrito indicado no existe.", statusCode: 400);
    }

    private static string? Telefono(string? telefono) => DatosPerfil.Opcional(telefono);
}

using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class ServiciosServicio(ReservasDb db)
{
    private IQueryable<ServicioNegocio> ServiciosDe(int negocioId, int? servicioId = null) =>
        db.Servicios.AsNoTracking()
            .Where(s => s.NegocioId == negocioId && (servicioId == null || s.ServicioId == servicioId))
            .OrderBy(s => s.Nombre).ThenBy(s => s.ServicioId)
            .Select(s => new ServicioNegocio(s.ServicioId, s.NegocioId, s.CategoriaId, s.Nombre, s.Descripcion,
                s.DuracionMinutos, s.Precio, s.AdmiteDomicilio, s.Activo));

    internal async Task<IResult> ListarPropios(int negocioId, int cuentaId, CancellationToken ct)
    {
        if (!await EsPropietario(db, negocioId, cuentaId, ct)) return Results.NotFound();
        return Results.Ok(await ServiciosDe(negocioId).ToListAsync(ct));
    }

    internal async Task<IResult> Crear(int negocioId, ServicioDatos datos, int cuentaId, CancellationToken ct)
    {
        var error = ServiciosValidacion.Validar(datos);
        if (error is not null) return error;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await EsPropietario(db, negocioId, cuentaId, ct)) return Results.NotFound();
            if (!await CategoriaCompatible(db, datos.CategoriaId, ct))
                return Results.Problem("La categoría debe existir y admitir servicios.", statusCode: 400);
            var nuevo = new Servicio
            {
                NegocioId = negocioId,
                CategoriaId = datos.CategoriaId,
                Nombre = datos.Nombre.Trim(),
                Descripcion = DatosPerfil.Opcional(datos.Descripcion),
                DuracionMinutos = datos.DuracionMinutos,
                Precio = datos.Precio,
                AdmiteDomicilio = datos.AdmiteDomicilio,
                Activo = datos.Activo
            };
            db.Servicios.Add(nuevo);
            await db.SaveChangesAsync(ct);
            var servicioId = nuevo.ServicioId;
            await tx.CommitAsync(ct);
            return Results.Created($"/api/negocios/{negocioId}/servicios/{servicioId}",
                await ServiciosDe(negocioId, servicioId).SingleAsync(ct));
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return Results.Problem("Ya existe un servicio con ese nombre en el negocio.", statusCode: 409);
        }
    }

    internal async Task<IResult> Editar(int negocioId, int servicioId, ServicioDatos datos, int cuentaId,
        CancellationToken ct)
    {
        var error = ServiciosValidacion.Validar(datos);
        if (error is not null) return error;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var negocio = await db.Database.SqlQuery<int>($"""
                SELECT NegocioId AS Value FROM dbo.Negocio WITH (UPDLOCK,HOLDLOCK)
                WHERE NegocioId={negocioId} AND PrestadorId={cuentaId}
                """).SingleOrDefaultAsync(ct);
            if (negocio == 0) return Results.NotFound();
            var anterior = await db.Database.SqlQuery<ServicioExistente>($"""
                SELECT DuracionMinutos,Activo FROM dbo.Servicio WITH (UPDLOCK,HOLDLOCK)
                WHERE ServicioId={servicioId} AND NegocioId={negocioId}
                """).SingleOrDefaultAsync(ct);
            if (anterior is null) return Results.NotFound();
            if (!await CategoriaCompatible(db, datos.CategoriaId, ct))
                return Results.Problem("La categoría debe existir y admitir servicios.", statusCode: 400);
            if ((anterior.DuracionMinutos != datos.DuracionMinutos || (anterior.Activo && !datos.Activo))
                && await TieneReservasComprometidas(db, servicioId, ct))
                return Results.Problem("No se puede cambiar duración o desactivar un servicio con reservas comprometidas.", statusCode: 409);
            if (!datos.AdmiteDomicilio && await TieneReservasComprometidas(db, servicioId, ct, soloDomicilio: true))
                return Results.Problem("No se puede retirar la atención a domicilio mientras existan reservas domiciliarias comprometidas.", statusCode: 409);
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Servicio SET CategoriaId={datos.CategoriaId},Nombre={datos.Nombre.Trim()},
                    Descripcion={DatosPerfil.Opcional(datos.Descripcion)},DuracionMinutos={datos.DuracionMinutos},
                    Precio={datos.Precio},AdmiteDomicilio={datos.AdmiteDomicilio},Activo={datos.Activo}
                WHERE ServicioId={servicioId} AND NegocioId={negocioId}
                """, ct);
            if (affected == 0) return Results.NotFound();
            await tx.CommitAsync(ct);
            return Results.Ok(await ServiciosDe(negocioId, servicioId).SingleAsync(ct));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Results.Problem("Ya existe un servicio con ese nombre en el negocio.", statusCode: 409);
        }
    }

    private static async Task<bool> EsPropietario(ReservasDb db, int negocioId, int cuentaId, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Negocio WHERE NegocioId={negocioId} AND PrestadorId={cuentaId}
            """).SingleAsync(ct) == 1;

    private static async Task<bool> CategoriaCompatible(ReservasDb db, int categoriaId, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Categoria WITH (UPDLOCK,HOLDLOCK)
            WHERE CategoriaId={categoriaId} AND Ambito IN ('SERVICIO','AMBOS')
            """).SingleAsync(ct) == 1;

    private static async Task<bool> TieneReservasComprometidas(ReservasDb db, int servicioId, CancellationToken ct,
        bool soloDomicilio = false) =>
        await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Reserva r
            JOIN dbo.EstadoReserva e ON e.Codigo=r.Estado
            WHERE r.ServicioId={servicioId} AND e.EsFinal=0
                AND ({soloDomicilio}=0 OR EXISTS (SELECT 1 FROM dbo.ReservaDomicilio d WHERE d.ReservaId=r.ReservaId))
            """).SingleAsync(ct) > 0;


}

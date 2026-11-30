using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class ValoracionesEndpoints
{
    internal static void MapValoraciones(this WebApplication app)
    {
        app.MapPost("/api/reservas/{id:int}/valoracion", Crear).RequireAuthorization(Permisos.Cliente).WithTags("Valoraciones");
        app.MapGet("/api/valoraciones", Consultar).WithTags("Valoraciones");
    }

    private static async Task<IResult> Crear(int id, DatosValoracion datos, ClaimsPrincipal user,
        ValoracionesServicio servicio, CancellationToken ct)
    {
        var comentario = DatosPerfil.Opcional(datos.Comentario);
        if (datos.Calificacion is < 1 or > 5 || comentario?.Length > 500) return Results.BadRequest();
        return await servicio.Crear(id, user.IdCuenta(), datos.Calificacion, comentario, ct)
            ? Results.Created($"/api/reservas/{id}/valoracion", datos)
            : Results.NotFound();
    }

    private static async Task<IResult> Consultar(int? servicioId, int? negocioId, int? pagina,
        ValoracionesServicio servicio, CancellationToken ct)
    {
        var page = pagina ?? 1;
        if (page is < 1 or > 100000 || (servicioId is null && negocioId is null)) return Results.BadRequest();
        var (total, promedio, items) = await servicio.Consultar(servicioId, negocioId, page, ct);
        return Results.Ok(new { Total = total, Promedio = promedio, Pagina = page, Items = items });
    }
}

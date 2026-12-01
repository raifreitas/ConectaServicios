namespace ConectaServicios.Api;

internal static class CatalogoEndpoints
{
    internal static void MapCatalogo(this WebApplication app)
    {
        var catalogo = app.MapGroup("/api/servicios").WithTags("Catálogo de Iquitos");
        catalogo.MapGet("", Buscar).Produces<PaginaCatalogo>().ProducesProblem(400);
        catalogo.MapGet("/{id:int}", Detalle).Produces<ServicioDisponible>().ProducesProblem(404);
        catalogo.MapGet("/{id:int}/turnos", ListarTurnos).Produces<List<TurnoDisponible>>().Produces(404);
    }

    private static async Task<IResult> Buscar(string? buscar, int? categoriaId, int? negocioId, decimal? precioMin,
        decimal? precioMax, double? latitud, double? longitud, HttpContext contexto, CatalogoServicio catalogo,
        CancellationToken ct, int pagina = 1, int tamanoPagina = 20)
    {
        var texto = buscar?.Trim() ?? "";
        if (texto.Length > 150) return Results.Problem("La búsqueda admite hasta 150 caracteres.", statusCode: 400);
        if (!GeografiaCatalogo.UbicacionValida(latitud, longitud))
            return Results.Problem("Envía latitud y longitud válidas para ordenar por distancia.", statusCode: 400);
        if (pagina < 1 || tamanoPagina is < 1 or > 100 || (long)(pagina - 1) * tamanoPagina > int.MaxValue)
            return Results.Problem("La página debe ser positiva y el tamaño debe estar entre 1 y 100.", statusCode: 400);
        if (categoriaId is <= 0 || negocioId is <= 0 || precioMin is < 0 || precioMax is < 0
            || precioMin > Servicios.PrecioMaximo || precioMax > Servicios.PrecioMaximo
            || (precioMin.HasValue && decimal.Round(precioMin.Value, 2) != precioMin.Value)
            || (precioMax.HasValue && decimal.Round(precioMax.Value, 2) != precioMax.Value)
            || (precioMin.HasValue && precioMax.HasValue && precioMin > precioMax))
            return Results.Problem("Revisa los filtros de categoría y negocio. Los precios deben estar entre 0 y 99999999.99 y tener como máximo dos decimales.", statusCode: 400);

        return Results.Ok(await catalogo.Buscar(texto, categoriaId, negocioId, precioMin, precioMax,
            CompraNegocio.Comprador(contexto), latitud, longitud, pagina, tamanoPagina, ct));
    }

    private static async Task<IResult> Detalle(int id, HttpContext contexto, CatalogoServicio catalogo, CancellationToken ct)
    {
        var servicio = await catalogo.Detalle(id, CompraNegocio.Comprador(contexto), ct);
        return servicio is null ? Results.NotFound() : Results.Ok(servicio);
    }

    private static async Task<IResult> ListarTurnos(int id, HttpContext contexto, ReservasDb db, CatalogoServicio catalogo, CancellationToken ct) =>
        await CompraNegocio.Vinculada(db, CompraNegocio.Comprador(contexto), null, id, ct)
            ? Results.NotFound() : Results.Ok(await catalogo.ListarTurnos(id, ct));
}

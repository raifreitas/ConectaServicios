namespace ConectaServicios.Api;

internal static class MapaNegociosEndpoints
{
    internal static void MapMapaNegocios(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/catalogo/mapa/sedes").WithTags("Mapa de negocios");
        grupo.MapGet("", Listar).Produces<VentanaNegocios>().ProducesProblem(400);
        grupo.MapGet("/{sedeId:int}", Ficha).Produces<FichaNegocio>().ProducesProblem(400).Produces(404);
    }

    private static async Task<IResult> Listar(double sur, double oeste, double norte, double este,
        string? buscar, double? latitud, double? longitud, int? radioMetros, int? articuloId,
        HttpContext contexto, MapaNegociosServicio servicio, CancellationToken ct)
    {
        string texto = buscar?.Trim() ?? "";
        if (!GeografiaCatalogo.UbicacionValida(sur, oeste) || !GeografiaCatalogo.UbicacionValida(norte, este)
            || sur >= norte || oeste >= este)
            return Results.Problem("Indica límites válidos para la zona visible del mapa.", statusCode: 400);
        if (!GeografiaCatalogo.UbicacionValida(latitud, longitud) || texto.Length > 150 || articuloId is <= 0
            || radioMetros is not null && (latitud is null || radioMetros is not (100 or 500 or 1000 or 5000)))
            return Results.Problem("Revisa la búsqueda, la ubicación y el radio del mapa.", statusCode: 400);

        return Results.Ok(await servicio.Listar(sur, oeste, norte, este, texto, latitud, longitud, radioMetros, articuloId,
            CompraNegocio.Comprador(contexto), ct));
    }

    private static async Task<IResult> Ficha(int sedeId, string? buscar, double? latitud, double? longitud, int? articuloId,
        HttpContext contexto, MapaNegociosServicio servicio, CancellationToken ct, int pagina = 1)
    {
        string texto = buscar?.Trim() ?? "";
        if (!GeografiaCatalogo.UbicacionValida(latitud, longitud) || texto.Length > 150 || articuloId is <= 0 || pagina is < 1 or > 100000)
            return Results.Problem("Revisa la búsqueda, la ubicación y la página.", statusCode: 400);
        var ficha = await servicio.Ficha(sedeId, texto, latitud, longitud, articuloId, CompraNegocio.Comprador(contexto), pagina, ct);
        return ficha is null ? Results.NotFound() : Results.Ok(ficha);
    }
}

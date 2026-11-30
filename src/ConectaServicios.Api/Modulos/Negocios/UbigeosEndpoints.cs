namespace ConectaServicios.Api;

internal static class UbigeosEndpoints
{
    internal static void MapUbigeos(this WebApplication app)
    {
        var ubigeos = app.MapGroup("/api/ubigeos").WithTags("Ubigeos");
        ubigeos.MapGet("/departamentos", Departamentos).Produces<List<DepartamentoItem>>();
        ubigeos.MapGet("/departamentos/{id}/provincias", Provincias).Produces<List<ProvinciaItem>>();
        ubigeos.MapGet("/provincias/{id}/distritos", Distritos).Produces<List<DistritoItem>>();
    }

    private static async Task<IResult> Departamentos(UbigeosServicio servicio, CancellationToken ct) =>
        Results.Ok(await servicio.Departamentos(ct));

    private static async Task<IResult> Provincias(string id, UbigeosServicio servicio, CancellationToken ct)
    {
        if (id.Length != 2 || !id.All(char.IsAsciiDigit))
            return Results.Problem("El código de departamento debe tener dos dígitos.", statusCode: 400);
        return Results.Ok(await servicio.Provincias(id, ct));
    }

    private static async Task<IResult> Distritos(string id, UbigeosServicio servicio, CancellationToken ct)
    {
        if (id.Length != 4 || !id.All(char.IsAsciiDigit))
            return Results.Problem("El código de provincia debe tener cuatro dígitos.", statusCode: 400);
        return Results.Ok(await servicio.Distritos(id, ct));
    }
}

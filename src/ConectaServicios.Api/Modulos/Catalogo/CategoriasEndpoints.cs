namespace ConectaServicios.Api;

internal static class CategoriasEndpoints
{
    internal static void MapCategorias(this WebApplication app)
    {
        app.MapGet("/api/categorias", Listar).WithTags("Categorías").Produces<List<CategoriaItem>>();
        var administracion = app.MapGroup("/api/administracion/categorias")
            .RequireAuthorization(Permisos.Administrador).WithTags("Administración de categorías");
        administracion.MapGet("", Listar).Produces<List<CategoriaItem>>();
        administracion.MapPost("", Crear).Produces<CategoriaItem>(201).ProducesProblem(400).ProducesProblem(409);
        administracion.MapPut("/{id:int}", Editar).Produces<CategoriaItem>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        administracion.MapDelete("/{id:int}", Eliminar).ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<IResult> Listar(CategoriasServicio servicio, CancellationToken ct) =>
        Results.Ok(await servicio.Listar(ct));

    private static async Task<IResult> Crear(CategoriaDatos datos, CategoriasServicio servicio, CancellationToken ct)
    {
        var (categoria, fallo) = await servicio.Crear(datos, ct);
        if (fallo is { } error) return ResponderFallo(error);
        return Results.Created($"/api/administracion/categorias/{categoria!.CategoriaId}", categoria);
    }

    private static async Task<IResult> Editar(int id, CategoriaDatos datos, CategoriasServicio servicio, CancellationToken ct)
    {
        var (categoria, fallo) = await servicio.Editar(id, datos, ct);
        return fallo is { } error ? ResponderFallo(error) : Results.Ok(categoria);
    }

    private static async Task<IResult> Eliminar(int id, CategoriasServicio servicio, CancellationToken ct)
    {
        var fallo = await servicio.Eliminar(id, ct);
        return fallo is { } error ? ResponderFallo(error) : Results.NoContent();
    }

    private static IResult ResponderFallo(CategoriasServicio.Fallo fallo) => fallo switch
    {
        CategoriasServicio.Fallo.DatosInvalidos => Results.Problem(
            "El nombre es obligatorio (máximo 80 caracteres) y el ámbito debe ser SERVICIO, PRODUCTO o AMBOS.", statusCode: 400),
        CategoriasServicio.Fallo.NombreDuplicado => Results.Problem(
            "Ya existe una categoría con ese nombre.", statusCode: 409),
        CategoriasServicio.Fallo.NoEncontrada => Results.NotFound(),
        CategoriasServicio.Fallo.AmbitoIncompatible => Results.Problem(
            "El ámbito nuevo no es compatible con los servicios o productos asociados.", statusCode: 409),
        CategoriasServicio.Fallo.EnUso => Results.Problem(
            "No se puede eliminar una categoría utilizada por servicios o productos.", statusCode: 409),
        _ => throw new ArgumentOutOfRangeException(nameof(fallo))
    };
}

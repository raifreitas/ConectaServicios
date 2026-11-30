using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class DireccionesEndpoints
{
    internal static void MapDirecciones(this WebApplication app)
    {
        var direcciones = app.MapGroup("/api/cuenta/direcciones").RequireAuthorization(Permisos.Cliente).WithTags("Mis direcciones");
        direcciones.MapGet("", Listar).Produces<List<DireccionPropia>>();
        direcciones.MapPost("", Crear).Produces<DireccionPropia>(201).ProducesProblem(400);
        direcciones.MapPut("/{id:int}", Editar).Produces<DireccionPropia>().ProducesProblem(400).ProducesProblem(404);
        direcciones.MapDelete("/{id:int}", Eliminar).ProducesProblem(404).ProducesProblem(409);
        direcciones.MapPut("/{id:int}/predeterminada", Predeterminada).ProducesProblem(404);
    }

    private static async Task<IResult> Listar(ClaimsPrincipal user, DireccionesServicio servicio, CancellationToken ct) =>
        Results.Ok(await servicio.Listar(user.IdCuenta(), ct));

    private static async Task<IResult> Crear(DireccionDatos datos, ClaimsPrincipal user, DireccionesServicio servicio, CancellationToken ct)
    {
        var (direccion, fallo) = await servicio.Guardar(datos, user.IdCuenta(), null, ct);
        if (fallo is { } error) return ResponderFallo(error);
        return Results.Created($"/api/cuenta/direcciones/{direccion!.DireccionId}", direccion);
    }

    private static async Task<IResult> Editar(int id, DireccionDatos datos, ClaimsPrincipal user, DireccionesServicio servicio, CancellationToken ct)
    {
        var (direccion, fallo) = await servicio.Guardar(datos, user.IdCuenta(), id, ct);
        return fallo is { } error ? ResponderFallo(error) : Results.Ok(direccion);
    }

    private static async Task<IResult> Predeterminada(int id, ClaimsPrincipal user, DireccionesServicio servicio, CancellationToken ct) =>
        await servicio.Predeterminada(id, user.IdCuenta(), ct) ? Results.NoContent() : Results.NotFound();

    private static async Task<IResult> Eliminar(int id, ClaimsPrincipal user, DireccionesServicio servicio, CancellationToken ct)
    {
        var fallo = await servicio.Eliminar(id, user.IdCuenta(), ct);
        return fallo is { } error ? ResponderFallo(error) : Results.NoContent();
    }

    private static IResult ResponderFallo(DireccionesServicio.Fallo fallo) => fallo switch
    {
        DireccionesServicio.Fallo.DatosInvalidos => Results.Problem(
            "Revisa el distrito, la dirección (máximo 200 caracteres), la referencia y las coordenadas.", statusCode: 400),
        DireccionesServicio.Fallo.DistritoInexistente => Results.Problem("El distrito indicado no existe.", statusCode: 400),
        DireccionesServicio.Fallo.NoEncontrada => Results.NotFound(),
        DireccionesServicio.Fallo.ModificacionBloqueada => Results.Problem(
            "La dirección está vinculada a un recurso que impide esta modificación.", statusCode: 409),
        DireccionesServicio.Fallo.EliminacionBloqueada => Results.Problem(
            "La dirección está marcada como predeterminada o se usa en una reserva.", statusCode: 409),
        _ => throw new ArgumentOutOfRangeException(nameof(fallo))
    };
}

using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class ServiciosEndpoints
{
    internal static void MapServicios(this WebApplication app)
    {
        var propios = app.MapGroup("/api/negocios/{negocioId:int}/servicios")
            .RequireAuthorization(Permisos.Prestador).WithTags("Servicios del negocio");
        propios.MapGet("", ListarPropios).Produces<List<ServicioNegocio>>().ProducesProblem(404);
        propios.MapPost("", Crear).Produces<ServicioNegocio>(201).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        propios.MapPut("/{servicioId:int}", Editar).Produces<ServicioNegocio>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
    }

    private static Task<IResult> ListarPropios(int negocioId, ClaimsPrincipal user, ServiciosServicio servicio, CancellationToken ct) =>
        servicio.ListarPropios(negocioId, user.IdCuenta(), ct);

    private static Task<IResult> Crear(int negocioId, ServicioDatos datos, ClaimsPrincipal user,
        ServiciosServicio servicio, CancellationToken ct) =>
        servicio.Crear(negocioId, datos, user.IdCuenta(), ct);

    private static Task<IResult> Editar(int negocioId, int servicioId, ServicioDatos datos, ClaimsPrincipal user,
        ServiciosServicio servicio, CancellationToken ct) =>
        servicio.Editar(negocioId, servicioId, datos, user.IdCuenta(), ct);
}

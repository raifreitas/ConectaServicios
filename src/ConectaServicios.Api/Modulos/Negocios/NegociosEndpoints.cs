using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class NegociosEndpoints
{
    internal static void MapNegocios(this WebApplication app)
    {
        var negocios = app.MapGroup("/api/negocios").RequireAuthorization(Permisos.Prestador).WithTags("Mis negocios");
        negocios.MapGet("", Listar).Produces<List<NegocioPropio>>();
        negocios.MapPost("", Crear).Produces<NegocioPropio>(201).ProducesProblem(400).ProducesProblem(409);
        negocios.MapGet("/{id:int}", Consultar).Produces<NegocioPropio>().ProducesProblem(404);
        negocios.MapPut("/{id:int}", Editar).Produces<NegocioPropio>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        negocios.MapGet("/{id:int}/sedes", ListarSedes).Produces<List<SedePropia>>().ProducesProblem(404);
        negocios.MapPost("/{id:int}/sedes", CrearSede).Produces<SedePropia>(201).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        negocios.MapPut("/{id:int}/sedes/{sedeId:int}", EditarSede).Produces<SedePropia>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
    }

    private static Task<IResult> Listar(ClaimsPrincipal user, NegociosServicio servicio, CancellationToken ct) =>
        servicio.Listar(user.IdCuenta(), ct);

    private static Task<IResult> Consultar(int id, ClaimsPrincipal user, NegociosServicio servicio, CancellationToken ct) =>
        servicio.Consultar(id, user.IdCuenta(), ct);

    private static Task<IResult> Crear(CrearNegocio datos, ClaimsPrincipal user, NegociosServicio servicio, CancellationToken ct) =>
        servicio.Crear(datos, user.IdCuenta(), ct);

    private static Task<IResult> Editar(int id, EditarNegocio datos, ClaimsPrincipal user, NegociosServicio servicio, CancellationToken ct) =>
        servicio.Editar(id, datos, user.IdCuenta(), ct);

    private static Task<IResult> ListarSedes(int id, ClaimsPrincipal user, NegociosServicio servicio, CancellationToken ct) =>
        servicio.ListarSedes(id, user.IdCuenta(), ct);

    private static Task<IResult> CrearSede(int id, DatosSede datos, ClaimsPrincipal user, NegociosServicio servicio, CancellationToken ct) =>
        servicio.CrearSede(id, datos, user.IdCuenta(), ct);

    private static Task<IResult> EditarSede(int id, int sedeId, DatosSede datos, ClaimsPrincipal user,
        NegociosServicio servicio, CancellationToken ct) =>
        servicio.EditarSede(id, sedeId, datos, user.IdCuenta(), ct);
}

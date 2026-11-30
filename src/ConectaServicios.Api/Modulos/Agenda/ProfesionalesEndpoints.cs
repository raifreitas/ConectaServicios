using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class ProfesionalesEndpoints
{
    internal static void MapProfesionales(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/negocios/{negocioId:int}/profesionales")
            .RequireAuthorization(Permisos.Prestador).WithTags("Profesionales");
        grupo.MapGet("", Listar);
        grupo.MapPost("", Crear);
        grupo.MapPut("/{id:int}", Editar);
        grupo.MapPut("/{id:int}/servicios/{servicioId:int}", Asignar);
        grupo.MapDelete("/{id:int}/servicios/{servicioId:int}", Quitar);
        grupo.MapGet("/{id:int}/servicios", ServiciosDe);
    }

    private static Task<IResult> Listar(int negocioId, ClaimsPrincipal user, ProfesionalesServicio servicio, CancellationToken ct) =>
        servicio.Listar(negocioId, user.IdCuenta(), ct);

    private static Task<IResult> Crear(int negocioId, DatosProfesional datos, ClaimsPrincipal user,
        ProfesionalesServicio servicio, CancellationToken ct) =>
        servicio.Guardar(negocioId, null, datos, user.IdCuenta(), ct);

    private static Task<IResult> Editar(int negocioId, int id, DatosProfesional datos, ClaimsPrincipal user,
        ProfesionalesServicio servicio, CancellationToken ct) =>
        servicio.Guardar(negocioId, id, datos, user.IdCuenta(), ct);

    private static Task<IResult> ServiciosDe(int negocioId, int id, ClaimsPrincipal user, ProfesionalesServicio servicio, CancellationToken ct) =>
        servicio.ServiciosDe(negocioId, id, user.IdCuenta(), ct);

    private static Task<IResult> Asignar(int negocioId, int id, int servicioId, ClaimsPrincipal user,
        ProfesionalesServicio servicio, CancellationToken ct) =>
        servicio.CambiarServicio(negocioId, id, servicioId, user.IdCuenta(), quitar: false, ct);

    private static Task<IResult> Quitar(int negocioId, int id, int servicioId, ClaimsPrincipal user,
        ProfesionalesServicio servicio, CancellationToken ct) =>
        servicio.CambiarServicio(negocioId, id, servicioId, user.IdCuenta(), quitar: true, ct);
}

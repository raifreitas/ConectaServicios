using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class AgendaEndpoints
{
    internal static void MapAgenda(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/negocios/{negocioId:int}/agenda").RequireAuthorization(Permisos.OperadorNegocio).WithTags("Agenda");
        grupo.MapGet("/horarios", Listar);
        grupo.MapPost("/horarios", Crear);
        grupo.MapPut("/horarios/{id:int}", Editar);
        grupo.MapPost("/horarios/{id:int}/turnos", Generar);
        grupo.MapPut("/turnos/{id:int}/bloqueo", Bloquear);
        app.MapGet("/api/servicios/{id:int}/agenda", Consultar).WithTags("Agenda pública");
    }

    private static Task<IResult> Listar(int negocioId, ClaimsPrincipal user, AgendaServicio servicio, CancellationToken ct) =>
        servicio.Listar(negocioId, user.IdCuenta(), ct);

    private static Task<IResult> Crear(int negocioId, DatosHorario datos, ClaimsPrincipal user,
        AgendaServicio servicio, CancellationToken ct) =>
        servicio.Guardar(negocioId, null, datos, user.IdCuenta(), ct);

    private static Task<IResult> Editar(int negocioId, int id, DatosHorario datos, ClaimsPrincipal user,
        AgendaServicio servicio, CancellationToken ct) =>
        servicio.Guardar(negocioId, id, datos, user.IdCuenta(), ct);

    private static Task<IResult> Generar(int negocioId, int id, GenerarTurnos datos, ClaimsPrincipal user,
        AgendaServicio servicio, CancellationToken ct) =>
        servicio.Generar(negocioId, id, datos, user.IdCuenta(), ct);

    private static Task<IResult> Bloquear(int negocioId, int id, BloquearTurno datos, ClaimsPrincipal user,
        AgendaServicio servicio, CancellationToken ct) =>
        servicio.Bloquear(negocioId, id, datos, user.IdCuenta(), ct);

    private static Task<IResult> Consultar(int id, int? profesionalId, AgendaServicio servicio, CancellationToken ct) =>
        servicio.Consultar(id, profesionalId, ct);
}

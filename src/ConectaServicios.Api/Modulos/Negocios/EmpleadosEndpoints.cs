using System.Security.Claims;
namespace ConectaServicios.Api;
internal static class EmpleadosEndpoints
{
    internal static void MapEmpleados(this WebApplication app)
    {
        var equipo = app.MapGroup("/api/negocios/{negocioId:int}/empleados").RequireAuthorization(Permisos.Prestador).WithTags("Empleados del negocio");
        equipo.MapGet("", (int negocioId, ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.Listar(negocioId, user.IdCuenta(), ct));
        equipo.MapPost("", (int negocioId, AltaEmpleado datos, ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.Agregar(negocioId, datos, user.IdCuenta(), ct)).Produces<EmpleadoItem>(201).ProducesProblem(400).ProducesProblem(409);
        equipo.MapPut("/{cuentaId:int}", (int negocioId, int cuentaId, CambioEmpleado datos, ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.Cambiar(negocioId, cuentaId, datos, user.IdCuenta(), ct));
        equipo.MapDelete("/{cuentaId:int}", (int negocioId, int cuentaId, ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.Cambiar(negocioId, cuentaId, null, user.IdCuenta(), ct));
        equipo.MapGet("/historial", (int negocioId, ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.Historial(negocioId, user.IdCuenta(), ct));
        app.MapGet("/api/cuenta/negocios-colaborador", (ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.MisNegocios(user.IdCuenta(), ct))
            .RequireAuthorization(Permisos.CuentaActiva).WithTags("Mi cuenta");
        app.MapGet("/api/negocios/{negocioId:int}/agenda/contexto", (int negocioId, ClaimsPrincipal user, EmpleadosServicio servicio, CancellationToken ct) => servicio.ContextoAgenda(negocioId, user.IdCuenta(), ct))
            .RequireAuthorization(Permisos.OperadorNegocio).WithTags("Agenda");
    }
}

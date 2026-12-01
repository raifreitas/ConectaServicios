using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class ReservasEndpoints
{
    internal static void MapReservas(this WebApplication app)
    {
        var reservas = app.MapGroup("/api/reservas").RequireAuthorization(Permisos.Cliente).WithTags("Mis reservas");
        reservas.MapGet("", Listar).Produces<List<ReservaCliente>>();
        reservas.MapGet("/{id:int}", Detalle).Produces<ReservaCliente>().ProducesProblem(404);
        reservas.MapPost("", Crear).Produces<ReservaCliente>(201).ProducesProblem(400).ProducesProblem(403).ProducesProblem(409);
        app.MapGet("/api/negocios/{negocioId:int}/reservas", DelNegocio).RequireAuthorization(Permisos.OperadorNegocio).WithTags("Gestión de reservas");
        app.MapPut("/api/reservas/{id:int}/estado", CambiarEstado).RequireAuthorization(Permisos.CuentaActiva).WithTags("Gestión de reservas");
        app.MapGet("/api/reservas/{id:int}/historial", Historial).RequireAuthorization(Permisos.CuentaActiva).WithTags("Gestión de reservas");
    }

    private static Task<IResult> Listar(ClaimsPrincipal usuario, ReservasServicio servicio, CancellationToken ct) =>
        servicio.Listar(usuario.IdCuenta(), ct);

    private static Task<IResult> Detalle(int id, ClaimsPrincipal usuario, ReservasServicio servicio, CancellationToken ct) =>
        servicio.Detalle(id, usuario.IdCuenta(), ct);

    private static Task<IResult> Crear(NuevaReserva datos, ClaimsPrincipal usuario, ReservasServicio servicio, CancellationToken ct) =>
        servicio.Crear(datos, usuario.IdCuenta(), ct);

    private static Task<IResult> DelNegocio(int negocioId, ClaimsPrincipal user, ReservasServicio servicio, CancellationToken ct) =>
        servicio.DelNegocio(negocioId, user.IdCuenta(), ct);

    private static Task<IResult> CambiarEstado(int id, CambioReserva datos, ClaimsPrincipal user,
        ReservasServicio servicio, CancellationToken ct) =>
        servicio.CambiarEstado(id, datos, user.IdCuenta(), ct);

    private static Task<IResult> Historial(int id, ClaimsPrincipal user, ReservasServicio servicio, CancellationToken ct) =>
        servicio.Historial(id, user.IdCuenta(), ct);
}

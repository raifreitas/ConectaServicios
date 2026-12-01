using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class PagosEndpoints
{
    internal static void MapPagos(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/pagos").RequireAuthorization(Permisos.CuentaActiva).WithTags("Pagos — simulación local");
        grupo.MapGet("", Listar).Produces<List<PagoItem>>();
        grupo.MapGet("/{id:int}", Detalle).Produces<PagoItem>();
        grupo.MapGet("/{id:int}/eventos", Eventos);
        grupo.MapGet("/{id:int}/reembolso", ConsultarReembolso).Produces<ReembolsoItem>();
        grupo.MapPost("", Crear).RequireAuthorization(Permisos.Cliente).Produces<PagoItem>(201).AddEndpointFilter(Pagos.SoloSimulacion);
        grupo.MapPost("/{id:int}/simular", Simular).RequireAuthorization(Permisos.Cliente).Produces<PagoItem>()
            .ProducesProblem(400).ProducesProblem(403).Produces(404).Produces(409).AddEndpointFilter(Pagos.SoloSimulacion);
        grupo.MapPost("/{id:int}/reembolso", Reembolsar).RequireAuthorization(Permisos.Prestador)
            .Produces<ReembolsoItem>().AddEndpointFilter(Pagos.SoloSimulacion);
    }

    private static Task<IResult> Crear(SolicitarPago datos, ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.Crear(datos, usuario.IdCuenta(), ct);

    private static Task<IResult> Simular(int id, NotificacionSimulada datos, ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.Simular(id, datos, usuario.IdCuenta(), ct);

    private static Task<IResult> Reembolsar(int id, SolicitarReembolso datos, ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.Reembolsar(id, datos, usuario.IdCuenta(), ct);

    private static Task<IResult> Listar(ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.Listar(usuario.IdCuenta(), ct);

    private static Task<IResult> Detalle(int id, ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.Detalle(id, usuario.IdCuenta(), ct);

    private static Task<IResult> Eventos(int id, ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.Eventos(id, usuario.IdCuenta(), ct);

    private static Task<IResult> ConsultarReembolso(int id, ClaimsPrincipal usuario, PagosServicio servicio, CancellationToken ct) =>
        servicio.ConsultarReembolso(id, usuario.IdCuenta(), ct);
}

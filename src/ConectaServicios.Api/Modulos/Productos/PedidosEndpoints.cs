using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class PedidosEndpoints
{
    internal static void MapPedidos(this WebApplication app)
    {
        var reservas = app.MapGroup("/api/reservas-productos").RequireAuthorization(Permisos.CuentaActiva).WithTags("Reservas de productos");
        reservas.MapPost("", Reservar).RequireAuthorization(Permisos.Cliente)
            .Produces(StatusCodes.Status201Created).ProducesProblem(403).ProducesProblem(409);
        reservas.MapGet("", Mias).RequireAuthorization(Permisos.Cliente);
        reservas.MapGet("/{id:int}", Detalle);
        reservas.MapPut("/{id:int}/estado", Estado);
        app.MapGet("/api/negocios/{negocioId:int}/reservas-productos", DelNegocio).RequireAuthorization(Permisos.OperadorNegocio).WithTags("Reservas de productos");
    }

    private static Task<IResult> Reservar(SolicitarProductos datos, ClaimsPrincipal usuario, PedidosServicio servicio, CancellationToken ct) =>
        servicio.Reservar(datos, usuario.IdCuenta(), ct);

    private static Task<IResult> Mias(ClaimsPrincipal usuario, PedidosServicio servicio, CancellationToken ct) =>
        servicio.Mias(usuario.IdCuenta(), ct);

    private static Task<IResult> DelNegocio(int negocioId, ClaimsPrincipal usuario, PedidosServicio servicio, CancellationToken ct) =>
        servicio.DelNegocio(negocioId, usuario.IdCuenta(), ct);

    private static Task<IResult> Detalle(int id, ClaimsPrincipal usuario, PedidosServicio servicio, CancellationToken ct) =>
        servicio.Detalle(id, usuario.IdCuenta(), ct);

    private static Task<IResult> Estado(int id, CambioReserva datos, ClaimsPrincipal usuario, PedidosServicio servicio, CancellationToken ct) =>
        servicio.Estado(id, datos, usuario.IdCuenta(), ct);
}

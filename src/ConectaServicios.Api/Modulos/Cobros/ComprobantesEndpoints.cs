using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class ComprobantesEndpoints
{
    internal static void MapComprobantes(this WebApplication app)
    {
        app.MapPost("/api/pagos/{id:int}/comprobante", Emitir).RequireAuthorization(Permisos.Prestador)
            .WithTags("Comprobantes — simulación local").Produces<ComprobanteItem>(201).AddEndpointFilter(Pagos.SoloSimulacion);
        app.MapGet("/api/pagos/{id:int}/comprobante", Consultar).RequireAuthorization(Permisos.CuentaActiva)
            .WithTags("Comprobantes — simulación local").Produces<ComprobanteItem>();
    }

    private static Task<IResult> Emitir(int id, EmitirComprobante datos, ClaimsPrincipal usuario, ComprobantesServicio servicio, CancellationToken ct) =>
        servicio.Emitir(id, datos, usuario.IdCuenta(), ct);

    private static Task<IResult> Consultar(int id, ClaimsPrincipal usuario, ComprobantesServicio servicio, CancellationToken ct) =>
        servicio.Consultar(id, usuario.IdCuenta(), ct);
}

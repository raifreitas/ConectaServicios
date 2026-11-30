using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class CatalogoProductosEndpoints
{
    internal static void MapCatalogoProductos(this WebApplication app)
    {
        app.MapGet("/api/productos", Catalogo).WithTags("Productos");
        var negocio = app.MapGroup("/api/negocios/{negocioId:int}/productos").RequireAuthorization(Permisos.Prestador).WithTags("Productos del negocio");
        negocio.MapGet("", Propios);
        negocio.MapPost("", Crear);
        negocio.MapPut("/{id:int}", Editar);
    }

    private static Task<IResult> Catalogo(string? buscar, int? negocioId, int? pagina,
        CatalogoProductosServicio servicio, CancellationToken ct) =>
        servicio.Catalogo(buscar, negocioId, pagina, ct);

    private static Task<IResult> Propios(int negocioId, ClaimsPrincipal user, CatalogoProductosServicio servicio,
        CancellationToken ct) =>
        servicio.Propios(negocioId, user.IdCuenta(), ct);

    private static Task<IResult> Crear(int negocioId, DatosProducto datos, ClaimsPrincipal user,
        CatalogoProductosServicio servicio, CancellationToken ct) =>
        servicio.Guardar(negocioId, null, datos, user.IdCuenta(), ct);

    private static Task<IResult> Editar(int negocioId, int id, DatosProducto datos, ClaimsPrincipal user,
        CatalogoProductosServicio servicio, CancellationToken ct) =>
        servicio.Guardar(negocioId, id, datos, user.IdCuenta(), ct);
}

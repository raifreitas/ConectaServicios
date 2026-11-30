using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class AdministradoresEndpoints
{
    internal static void MapAdministradores(this WebApplication app)
    {
        var administradores = app.MapGroup("/api/administracion/administradores")
            .RequireAuthorization(Permisos.Administrador).WithTags("Administración interna");
        administradores.MapGet("", Listar).Produces<List<PerfilAdministrador>>().ProducesProblem(400);
        administradores.MapPost("", Asignar).Produces(201).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<IResult> Listar(int? pagina, AdministradoresServicio servicio, CancellationToken ct)
    {
        var numero = pagina ?? 1;
        if (numero is < 1 or > 100000)
            return Results.Problem("La página debe estar entre 1 y 100000.", statusCode: 400);
        return Results.Ok(await servicio.Listar(numero, ct));
    }

    private static async Task<IResult> Asignar(AsignarAdministrador datos, ClaimsPrincipal user,
        AdministradoresServicio servicio, CancellationToken ct)
    {
        if (datos.CuentaId <= 0)
            return Results.Problem("Indica una cuenta válida.", statusCode: 400);
        var asignadorId = user.IdCuenta();
        var fallo = await servicio.Asignar(datos.CuentaId, asignadorId, ct);
        return fallo switch
        {
            null => Results.Created("/api/administracion/administradores", new { datos.CuentaId, AsignadoPorCuentaId = asignadorId }),
            AdministradoresServicio.Fallo.NoDisponible => Results.Problem(
                "La cuenta debe existir y estar activa, y el asignador debe conservar su permiso.", statusCode: 404),
            AdministradoresServicio.Fallo.Duplicado => Results.Problem("La cuenta ya es administradora.", statusCode: 409),
            _ => throw new ArgumentOutOfRangeException(nameof(fallo))
        };
    }
}

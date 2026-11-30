using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class CuentasEndpoints
{
    internal static void MapCuentas(this WebApplication app)
    {
        var cuenta = app.MapGroup("/api/cuenta").RequireAuthorization(Permisos.CuentaActiva).WithTags("Mi cuenta");
        cuenta.MapGet("", Consultar).Produces<PerfilCuenta>();
        cuenta.MapPut("", Editar).Produces<PerfilCuenta>().ProducesProblem(400).ProducesProblem(409);
        cuenta.MapPost("/cliente", ActivarCliente).Produces<PerfilCuenta>(201).ProducesProblem(409);
    }

    private static async Task<IResult> Consultar(ClaimsPrincipal user, CuentasServicio servicio, CancellationToken ct) =>
        Results.Ok(await servicio.Perfil(user.IdCuenta(), ct));

    private static async Task<IResult> Editar(EditarPerfil datos, ClaimsPrincipal user, CuentasServicio servicio,
        CancellationToken ct)
    {
        var (perfil, fallo) = await servicio.Editar(datos, user.IdCuenta(), ct);
        return fallo switch
        {
            null => Results.Ok(perfil),
            CuentasServicio.FalloEdicion.DatosInvalidos => Results.Problem(
                "Revisa el correo, los nombres y los apellidos.", statusCode: 400),
            CuentasServicio.FalloEdicion.TelefonoInvalido => Results.Problem(
                "El teléfono admite de 6 a 16 caracteres, dígitos y el signo +.", statusCode: 400),
            CuentasServicio.FalloEdicion.CorreoDuplicado => Results.Problem(
                "El correo ya está registrado.", statusCode: 409),
            _ => throw new ArgumentOutOfRangeException(nameof(fallo))
        };
    }

    private static async Task<IResult> ActivarCliente(ClaimsPrincipal user, CuentasServicio servicio, CancellationToken ct)
    {
        var perfil = await servicio.ActivarCliente(user.IdCuenta(), ct);
        return perfil is null
            ? Results.Problem("La cuenta ya tiene perfil de cliente.", statusCode: 409)
            : Results.Created("/api/cuenta", perfil);
    }
}

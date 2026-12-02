using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class PrestadoresEndpoints
{
    internal static void MapPrestadores(this WebApplication app)
    {
        var perfil = app.MapGroup("/api/cuenta/prestador").WithTags("Mi perfil de prestador");
        perfil.MapPost("", Crear).RequireAuthorization(Permisos.CuentaActiva)
            .Produces<PerfilPrestador>(201).ProducesProblem(400).ProducesProblem(409);
        perfil.MapGet("", Consultar).RequireAuthorization(Permisos.Prestador).Produces<PerfilPrestador>();
        perfil.MapPut("", Editar).RequireAuthorization(Permisos.Prestador)
            .Produces<PerfilPrestador>().ProducesProblem(400).ProducesProblem(409);
    }

    private static async Task<IResult> Consultar(ClaimsPrincipal user, PrestadoresServicio servicio, CancellationToken ct) =>
        Results.Ok(await servicio.Perfil(user.IdCuenta(), ct));

    private static async Task<IResult> Crear(DatosPrestador datos, ClaimsPrincipal user, PrestadoresServicio servicio,
        CancellationToken ct)
    {
        var (perfil, fallo) = await servicio.Guardar(datos, user.IdCuenta(), crear: true, ct);
        return fallo is { } error ? ResponderFallo(error) : Results.Created("/api/cuenta/prestador", perfil);
    }

    private static async Task<IResult> Editar(DatosPrestador datos, ClaimsPrincipal user, PrestadoresServicio servicio,
        CancellationToken ct)
    {
        var (perfil, fallo) = await servicio.Guardar(datos, user.IdCuenta(), crear: false, ct);
        return fallo is { } error ? ResponderFallo(error) : Results.Ok(perfil);
    }

    private static IResult ResponderFallo(PrestadoresServicio.Fallo fallo) => fallo switch
    {
        PrestadoresServicio.Fallo.TipoInvalido => Results.Problem(
            "El tipo debe ser INDEPENDIENTE o EMPRESA.", statusCode: 400),
        PrestadoresServicio.Fallo.DocumentoInvalido => Results.Problem(
            "Indica tipo y número de documento juntos. El número admite hasta 12 caracteres.", statusCode: 400),
        PrestadoresServicio.Fallo.DniInvalido => Results.Problem(
            "El DNI debe tener ocho dígitos.", statusCode: 400),
        PrestadoresServicio.Fallo.RucInvalido => Results.Problem(
            "El RUC debe tener once dígitos y comenzar por 1 o 2.", statusCode: 400),
        PrestadoresServicio.Fallo.DatosIncompletos => Results.Problem(
            "El independiente requiere documento. La empresa requiere RUC y razón social de hasta 150 caracteres.", statusCode: 400),
        PrestadoresServicio.Fallo.Duplicado => Results.Problem(
            "El perfil, documento o RUC ya está registrado.", statusCode: 409),
        PrestadoresServicio.Fallo.AceptacionesFaltantes => Results.Problem(
            "Acepta las condiciones de vendedor, publicación y gestión de pedidos.", statusCode: 400),
        _ => throw new ArgumentOutOfRangeException(nameof(fallo))
    };
}

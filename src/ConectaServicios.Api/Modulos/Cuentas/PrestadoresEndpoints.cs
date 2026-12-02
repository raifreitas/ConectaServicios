using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class PrestadoresEndpoints
{
    internal static void MapPrestadores(this WebApplication app)
    {
        var perfil = app.MapGroup("/api/cuenta/prestador").WithTags("Mi perfil de prestador");
        perfil.MapPost("", Crear).RequireAuthorization(Permisos.Cliente)
            .Produces<SolicitudPrestador>(201).ProducesProblem(400).ProducesProblem(409);
        perfil.MapGet("/solicitud", Estado).RequireAuthorization(Permisos.CuentaActiva)
            .Produces<SolicitudPrestador>().Produces(404);
        perfil.MapGet("", Consultar).RequireAuthorization(Permisos.Prestador).Produces<PerfilPrestador>();
        perfil.MapPut("", Editar).RequireAuthorization(Permisos.Prestador)
            .Produces<PerfilPrestador>().ProducesProblem(400).ProducesProblem(409);

        var revision = app.MapGroup("/api/administracion/solicitudes-prestador")
            .RequireAuthorization(Permisos.Administrador).WithTags("Administración interna");
        revision.MapGet("", Pendientes).Produces<List<SolicitudPrestadorPendiente>>().ProducesProblem(400);
        revision.MapPost("/{cuentaId:int}/aprobar", Aprobar).Produces<SolicitudPrestador>()
            .Produces(403).Produces(404).ProducesProblem(409);
        revision.MapPost("/{cuentaId:int}/rechazar", Rechazar).Produces<SolicitudPrestador>()
            .ProducesProblem(400).Produces(403).Produces(404).ProducesProblem(409);
    }

    private static async Task<IResult> Consultar(ClaimsPrincipal user, PrestadoresServicio servicio, CancellationToken ct) =>
        Results.Ok(await servicio.Perfil(user.IdCuenta(), ct));

    private static async Task<IResult> Crear(DatosPrestador datos, ClaimsPrincipal user, PrestadoresServicio servicio,
        CancellationToken ct)
    {
        var id = user.IdCuenta();
        var (perfil, fallo) = await servicio.Guardar(datos, id, crear: true, ct);
        return fallo is { } error ? ResponderFallo(error) : Results.Created("/api/cuenta/prestador/solicitud",
            new SolicitudPrestador("PENDIENTE", perfil!.FechaAltaUtc, null, null));
    }

    private static async Task<IResult> Estado(ClaimsPrincipal user, PrestadoresServicio servicio, CancellationToken ct) =>
        await servicio.Estado(user.IdCuenta(), ct) is { } estado ? Results.Ok(estado) : Results.NotFound();

    private static async Task<IResult> Pendientes(int? pagina, PrestadoresServicio servicio, CancellationToken ct) =>
        (pagina ?? 1) is < 1 or > 100000 ? Results.Problem("La página debe estar entre 1 y 100000.", statusCode: 400)
            : Results.Ok(await servicio.Pendientes(pagina ?? 1, ct));

    private static Task<IResult> Aprobar(int cuentaId, ClaimsPrincipal user, PrestadoresServicio servicio, CancellationToken ct) =>
        Revisar(cuentaId, user, servicio, null, ct);

    private static async Task<IResult> Rechazar(int cuentaId, RechazarSolicitudPrestador datos, ClaimsPrincipal user,
        PrestadoresServicio servicio, CancellationToken ct)
    {
        var motivo = datos.Motivo?.Trim();
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Length > 500)
            return Results.Problem("Indica un motivo de rechazo de hasta 500 caracteres.", statusCode: 400);
        return await Revisar(cuentaId, user, servicio, motivo, ct);
    }

    private static async Task<IResult> Revisar(int cuentaId, ClaimsPrincipal user, PrestadoresServicio servicio,
        string? motivo, CancellationToken ct) => (await servicio.Revisar(cuentaId, user.IdCuenta(), motivo, ct)) switch
    {
        null => Results.Ok(await servicio.Estado(cuentaId, ct)),
        PrestadoresServicio.FalloRevision.SinPermiso => Results.Forbid(),
        PrestadoresServicio.FalloRevision.NoExiste => Results.NotFound(),
        PrestadoresServicio.FalloRevision.YaRevisada => Results.Problem("La solicitud ya fue revisada.", statusCode: 409),
        _ => throw new InvalidOperationException()
    };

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

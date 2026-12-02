namespace ConectaServicios.Api;

internal static class AutenticacionEndpoints
{
    internal static void MapAutenticacion(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Cuenta");
        auth.MapPost("/registro", Registrar).Produces<Sesion>().ProducesProblem(400).ProducesProblem(409);
        auth.MapPost("/login", Ingresar).Produces<Sesion>().ProducesProblem(401);
    }

    private static async Task<IResult> Registrar(Registro datos, AutenticacionServicio servicio, CancellationToken ct)
    {
        var (sesion, fallo) = await servicio.Registrar(datos, ct);
        return fallo switch
        {
            null => Results.Ok(sesion),
            AutenticacionServicio.FalloRegistro.CorreoInvalido => Results.Problem(
                "Ingresa un correo electrónico válido.", statusCode: 400),
            AutenticacionServicio.FalloRegistro.ContrasenaInvalida => Results.Problem(
                "Usa una contraseña de entre 10 y 128 caracteres.", statusCode: 400),
            AutenticacionServicio.FalloRegistro.NombresInvalidos => Results.Problem(
                "Revisa los nombres (máximo 100 caracteres) y los apellidos (máximo 60).", statusCode: 400),
            AutenticacionServicio.FalloRegistro.CorreoDuplicado => Results.Problem(
                "El correo ya está registrado.", statusCode: 409),
            AutenticacionServicio.FalloRegistro.AceptacionesFaltantes => Results.Problem(
                "Acepta los términos y condiciones y el aviso de privacidad para crear la cuenta.", statusCode: 400),
            _ => throw new ArgumentOutOfRangeException(nameof(fallo))
        };
    }

    private static async Task<IResult> Ingresar(Login datos, AutenticacionServicio servicio, CancellationToken ct)
    {
        var sesion = await servicio.Ingresar(datos, ct);
        return sesion is null
            ? Results.Problem("Correo o contraseña incorrectos.", statusCode: 401)
            : Results.Ok(sesion);
    }
}

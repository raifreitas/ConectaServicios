namespace ConectaServicios.Api;

internal static class NegociosValidacion
{
    internal static IResult? ValidarNegocio(string? nombre, string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 120 || descripcion?.Length > 500)
            return Results.Problem("El nombre comercial es obligatorio (máximo 120 caracteres) y la descripción admite hasta 500.", statusCode: 400);
        return null;
    }
}

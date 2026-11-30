namespace ConectaServicios.Api;

internal static class ServiciosValidacion
{
    internal static IResult? Validar(ServicioDatos datos)
    {
        if (datos.CategoriaId <= 0 || string.IsNullOrWhiteSpace(datos.Nombre) || datos.Nombre.Trim().Length > 120
            || datos.Descripcion?.Trim().Length > 500 || datos.DuracionMinutos is < 1 or > 720
            || datos.Precio <= 0 || datos.Precio > Servicios.PrecioMaximo || decimal.Round(datos.Precio, 2) != datos.Precio)
            return Results.Problem("Indica categoría, nombre, duración entre 1 y 720 minutos y precio entre 0.01 y 99999999.99 con dos decimales como máximo.", statusCode: 400);
        return null;
    }
}

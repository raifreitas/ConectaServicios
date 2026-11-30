namespace ConectaServicios.Api;

internal static class SedesValidacion
{
    internal static IResult? Validar(DatosSede? datos)
    {
        if (datos is null || string.IsNullOrWhiteSpace(datos.Nombre) || datos.Nombre.Trim().Length > 80
            || string.IsNullOrWhiteSpace(datos.DistritoId) || datos.DistritoId.Length != 6 || !datos.DistritoId.All(char.IsAsciiDigit)
            || string.IsNullOrWhiteSpace(datos.Linea) || datos.Linea.Trim().Length > 200
            || datos.Referencia?.Trim().Length > 200
            || datos.Latitud is < -90 or > 90 || datos.Longitud is < -180 or > 180
            || (datos.Latitud is decimal latitud && decimal.Round(latitud, 6) != latitud)
            || (datos.Longitud is decimal longitud && decimal.Round(longitud, 6) != longitud)
            || (datos.EsPrincipal && !datos.Activa)
            || (datos.Latitud is null) != (datos.Longitud is null))
            return Results.Problem("Revisa el nombre, dirección, distrito, referencia y coordenadas de la sede.", statusCode: 400);
        var telefono = DatosPerfil.Opcional(datos.Telefono);
        if (telefono is not null && (telefono.Length is < 6 or > 16 || !telefono.All(c => c is >= '0' and <= '9' or '+')))
            return Results.Problem("El teléfono admite de 6 a 16 caracteres, dígitos y el signo +.", statusCode: 400);
        return null;
    }
}

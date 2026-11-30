namespace ConectaServicios.Api;

internal static class DireccionesValidacion
{
    internal static bool Valida(DireccionDatos datos) =>
        !(string.IsNullOrWhiteSpace(datos.DistritoId) || datos.DistritoId.Length != 6 || !datos.DistritoId.All(char.IsAsciiDigit)
            || string.IsNullOrWhiteSpace(datos.Linea) || datos.Linea.Trim().Length > 200
            || datos.Referencia?.Trim().Length > 200
            || (datos.Latitud is < -90 or > 90) || (datos.Longitud is < -180 or > 180)
            || (datos.Latitud is decimal latitud && decimal.Round(latitud, 6) != latitud)
            || (datos.Longitud is decimal longitud && decimal.Round(longitud, 6) != longitud)
            || (datos.Latitud is null) != (datos.Longitud is null));
}

namespace ConectaServicios.Api;

internal static class CategoriasValidacion
{
    internal static CategoriaDatos? Normalizar(CategoriaDatos datos)
    {
        var nombre = datos.Nombre?.Trim();
        var ambito = datos.Ambito?.Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(nombre) || nombre.Length > 80 || ambito is not ("SERVICIO" or "PRODUCTO" or "AMBOS")
            ? null
            : new CategoriaDatos(nombre, ambito);
    }
}

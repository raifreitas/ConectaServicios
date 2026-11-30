namespace ConectaServicios.Api;

internal record DatosSede(string Nombre, string? Telefono, string DistritoId, string Linea, string? Referencia,
    decimal? Latitud, decimal? Longitud, bool OfreceDelivery, bool EsPrincipal = false, bool Activa = true);
internal record CrearNegocio(string NombreComercial, string? Descripcion, DatosSede PrimeraSede);
internal record EditarNegocio(string NombreComercial, string? Descripcion, string Estado);
internal record NegocioPropio(int NegocioId, string NombreComercial, string? Descripcion, string Estado, int SedesActivas);
internal record SedePropia(int SedeId, int NegocioId, string Nombre, string? Telefono, bool EsPrincipal,
    bool OfreceDelivery, bool Activa, int DireccionId, string DistritoId, string Distrito, string ProvinciaId,
    string Provincia, string DepartamentoId, string Departamento, string Linea, string? Referencia,
    decimal? Latitud, decimal? Longitud);
internal record SedeEstado(int SedeId, bool Activa);

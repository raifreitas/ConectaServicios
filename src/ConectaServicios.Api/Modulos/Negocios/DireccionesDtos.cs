namespace ConectaServicios.Api;

internal record DireccionDatos(string DistritoId, string Linea, string? Referencia, decimal? Latitud, decimal? Longitud);
internal record DireccionPropia(int DireccionId, string DistritoId, string Distrito, string ProvinciaId, string Provincia,
    string DepartamentoId, string Departamento, string Linea, string? Referencia, decimal? Latitud, decimal? Longitud,
    DateTimeOffset FechaRegistroUtc, bool Predeterminada);

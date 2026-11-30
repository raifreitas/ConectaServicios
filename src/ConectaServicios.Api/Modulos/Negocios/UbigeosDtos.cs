namespace ConectaServicios.Api;

internal record DepartamentoItem(string DepartamentoId, string Nombre);
internal record ProvinciaItem(string ProvinciaId, string DepartamentoId, string Nombre);
internal record DistritoItem(string DistritoId, string ProvinciaId, string Nombre);

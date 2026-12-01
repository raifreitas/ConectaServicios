namespace ConectaServicios.Api;

internal record ServicioDisponible(int ServicioId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    string Negocio, string Categoria, decimal Precio, short DuracionMinutos, bool AdmiteDomicilio, double? DistanciaMetros);
internal record PaginaCatalogo(IReadOnlyList<ServicioDisponible> Items, int Total, int Pagina, int TamanoPagina);
internal record TurnoDisponible(int TurnoId, string Profesional, string Sede, string Direccion, DateTimeOffset InicioUtc, DateTimeOffset FinUtc);

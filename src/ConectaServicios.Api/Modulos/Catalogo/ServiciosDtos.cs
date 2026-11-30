namespace ConectaServicios.Api;

internal record ServicioDatos(int CategoriaId, string Nombre, string? Descripcion, short DuracionMinutos,
    decimal Precio, bool AdmiteDomicilio, bool Activo);
internal record ServicioNegocio(int ServicioId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    short DuracionMinutos, decimal Precio, bool AdmiteDomicilio, bool Activo);
internal record ServicioExistente(short DuracionMinutos, bool Activo);

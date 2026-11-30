namespace ConectaServicios.Api;

internal record DatosValoracion(byte Calificacion, string? Comentario);
internal record ValoracionItem(byte Calificacion, string? Comentario, DateTimeOffset FechaValoracionUtc);

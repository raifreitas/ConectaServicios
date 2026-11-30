namespace ConectaServicios.Api;

internal sealed class Valoracion
{
    public int ReservaId { get; set; }
    public byte Calificacion { get; set; }
    public string? Comentario { get; set; }
    public DateTime FechaValoracionUtc { get; set; }
}

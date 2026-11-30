namespace ConectaServicios.Api;

internal sealed class Reserva
{
    public int ReservaId { get; set; }
    public int TurnoId { get; set; }
    public int ClienteId { get; set; }
    public int ServicioId { get; set; }
    public decimal PrecioAcordado { get; set; }
    public DateTime FechaReservaUtc { get; set; }
    public required string Estado { get; set; }
    public required byte[] Version { get; set; }
}

namespace ConectaServicios.Api;

internal sealed class HistorialEstadoReserva
{
    public int HistorialId { get; set; }
    public int ReservaId { get; set; }
    public required string Estado { get; set; }
    public int? CuentaId { get; set; }
    public DateTime FechaCambioUtc { get; set; }
    public string? Motivo { get; set; }
}

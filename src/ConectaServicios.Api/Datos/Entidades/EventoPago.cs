namespace ConectaServicios.Api;

internal sealed class EventoPago
{
    public Guid EventoId { get; set; }
    public int PagoId { get; set; }
    public required string Resultado { get; set; }
    public int CuentaId { get; set; }
    public DateTime FechaUtc { get; set; }
}

namespace ConectaServicios.Api;

internal sealed class Reembolso
{
    public int ReembolsoId { get; set; }
    public int PagoId { get; set; }
    public int CuentaId { get; set; }
    public decimal Monto { get; set; }
    public required string Motivo { get; set; }
    public DateTime FechaUtc { get; set; }
}

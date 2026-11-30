namespace ConectaServicios.Api;

internal sealed class Pago
{
    public int PagoId { get; set; }
    public int? ReservaId { get; set; }
    public int? ReservaProductoId { get; set; }
    public Guid? ClaveOperacion { get; set; }
    public decimal Monto { get; set; }
    public required string MetodoPago { get; set; }
    public required string Estado { get; set; }
    public string? ReferenciaPasarela { get; set; }
    public DateTime FechaPagoUtc { get; set; }
    public DateTime? FechaEstadoUtc { get; set; }
    public bool Simulado { get; set; }
}

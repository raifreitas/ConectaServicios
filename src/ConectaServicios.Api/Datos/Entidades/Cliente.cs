namespace ConectaServicios.Api;

internal sealed class Cliente
{
    public int CuentaId { get; set; }
    public int? DireccionPredeterminadaId { get; set; }
    public DateTime FechaAltaUtc { get; set; }
    public Cuenta? Cuenta { get; set; }
}

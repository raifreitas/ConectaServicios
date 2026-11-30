namespace ConectaServicios.Api;

internal sealed class Administrador
{
    public int CuentaId { get; set; }
    public DateTime FechaAsignacionUtc { get; set; }
    public int? AsignadoPorCuentaId { get; set; }
}

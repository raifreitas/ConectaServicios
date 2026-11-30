namespace ConectaServicios.Api;

internal sealed class HistorialReservaProducto
{
    public int HistorialId { get; set; }
    public int ReservaProductoId { get; set; }
    public required string Estado { get; set; }
    public int CuentaId { get; set; }
    public string? Motivo { get; set; }
    public DateTime FechaUtc { get; set; }
}

namespace ConectaServicios.Api;

internal sealed class ReservaProducto
{
    public int ReservaProductoId { get; set; }
    public Guid ClaveOperacion { get; set; }
    public int ClienteId { get; set; }
    public int NegocioId { get; set; }
    public required string Estado { get; set; }
    public DateTime FechaReservaUtc { get; set; }
    public required byte[] Version { get; set; }
}

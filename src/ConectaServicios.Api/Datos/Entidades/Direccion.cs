namespace ConectaServicios.Api;

internal sealed class Direccion
{
    public int DireccionId { get; set; }
    public int? CuentaId { get; set; }
    public required string DistritoId { get; set; }
    public required string Linea { get; set; }
    public string? Referencia { get; set; }
    public decimal? Latitud { get; set; }
    public decimal? Longitud { get; set; }
    public DateTime FechaRegistroUtc { get; set; }
}

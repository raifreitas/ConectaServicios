namespace ConectaServicios.Api;

internal sealed class Negocio
{
    public int NegocioId { get; set; }
    public int PrestadorId { get; set; }
    public required string NombreComercial { get; set; }
    public string? Descripcion { get; set; }
    public DateTime FechaCreacionUtc { get; set; }
    public required string Estado { get; set; }
}

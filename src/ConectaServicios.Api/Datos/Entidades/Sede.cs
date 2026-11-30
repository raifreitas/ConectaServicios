namespace ConectaServicios.Api;

internal sealed class Sede
{
    public int SedeId { get; set; }
    public int NegocioId { get; set; }
    public int DireccionId { get; set; }
    public required string Nombre { get; set; }
    public string? Telefono { get; set; }
    public bool EsPrincipal { get; set; }
    public bool OfreceDelivery { get; set; }
    public bool Activa { get; set; }
}

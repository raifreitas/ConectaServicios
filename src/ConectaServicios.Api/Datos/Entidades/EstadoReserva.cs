namespace ConectaServicios.Api;

internal sealed class EstadoReserva
{
    public required string Codigo { get; set; }
    public required string Descripcion { get; set; }
    public bool EsFinal { get; set; }
}

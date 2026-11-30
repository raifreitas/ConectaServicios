namespace ConectaServicios.Api;

internal sealed class Servicio
{
    public int ServicioId { get; set; }
    public int NegocioId { get; set; }
    public int CategoriaId { get; set; }
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public short DuracionMinutos { get; set; }
    public decimal Precio { get; set; }
    public bool AdmiteDomicilio { get; set; }
    public bool Activo { get; set; }
}

namespace ConectaServicios.Api;

internal sealed class ArticuloCatalogo
{
    public int ArticuloId { get; set; }
    public required string Nombre { get; set; }
    public required string Marca { get; set; }
    public required string Presentacion { get; set; }
}

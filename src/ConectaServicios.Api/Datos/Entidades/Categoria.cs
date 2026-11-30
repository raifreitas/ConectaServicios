namespace ConectaServicios.Api;

internal sealed class Categoria
{
    public int CategoriaId { get; set; }
    public required string Nombre { get; set; }
    public required string Ambito { get; set; }
}

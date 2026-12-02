namespace ConectaServicios.Api;

internal sealed class Producto
{
    public int ProductoId { get; set; }
    public int NegocioId { get; set; }
    public int CategoriaId { get; set; }
    public int? ArticuloId { get; set; }
    public required string Nombre { get; set; }
    public string? Descripcion { get; set; }
    public decimal Precio { get; set; }
    public bool ControlaStock { get; set; }
    public int? StockDisponible { get; set; }
    public bool Activo { get; set; }
}

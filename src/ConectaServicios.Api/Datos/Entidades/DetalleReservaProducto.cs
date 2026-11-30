namespace ConectaServicios.Api;

internal sealed class DetalleReservaProducto
{
    public int ReservaProductoId { get; set; }
    public int ProductoId { get; set; }
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public bool StockDescontado { get; set; }
}

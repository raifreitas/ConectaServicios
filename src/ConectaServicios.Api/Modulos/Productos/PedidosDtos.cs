namespace ConectaServicios.Api;

internal record LineaProducto(int ProductoId, int Cantidad);
internal record SolicitarProductos(int NegocioId, Guid ClaveOperacion, List<LineaProducto> Productos);
internal record PedidoItem(int ReservaProductoId, int ClienteId, int NegocioId, string Estado, byte[] Version,
    DateTimeOffset FechaReservaUtc, decimal Total);
internal record DetalleProducto(int ProductoId, string Nombre, int Cantidad, decimal PrecioUnitario);

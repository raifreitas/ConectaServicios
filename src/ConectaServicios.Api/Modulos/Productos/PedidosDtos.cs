namespace ConectaServicios.Api;

internal record LineaProducto(int ProductoId, int Cantidad);
internal record SolicitarProductos(int NegocioId, Guid ClaveOperacion, List<LineaProducto> Productos,
    string? ModalidadEntrega = null, int? DireccionEntregaId = null, int? SedeRecojoId = null);
internal record PedidoItem(int ReservaProductoId, int ClienteId, int NegocioId, string Estado, byte[] Version,
    DateTimeOffset FechaReservaUtc, decimal Total, string? ModalidadEntrega, string? DireccionEntrega, int? DireccionEntregaId, int? SedeRecojoId,
    string? SedeRecojoDireccion);
internal record DetalleProducto(int ProductoId, string Nombre, int Cantidad, decimal PrecioUnitario);

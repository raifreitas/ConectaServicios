namespace ConectaServicios.Api;

internal record ProductoCatalogoItem(int ProductoId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    decimal Precio, bool ControlaStock, int? StockDisponible, bool Activo, double? DistanciaMetros,
    string Negocio, string Categoria, string? TelefonoWhatsApp, int Ventas, int VentasNegocio,
    int? ArticuloId, string? Marca, string? Presentacion);
internal record PaginaProductosCatalogo(int Total, int Pagina, IReadOnlyList<ProductoCatalogoItem> Items);

internal record DatosProducto(int CategoriaId, string Nombre, string? Descripcion, decimal Precio,
    bool ControlaStock, int? StockDisponible, bool Activo = true, int? ArticuloId = null);
internal record ProductoItem(int ProductoId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    decimal Precio, bool ControlaStock, int? StockDisponible, bool Activo, int? ArticuloId);

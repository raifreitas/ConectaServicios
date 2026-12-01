namespace ConectaServicios.Api;

internal record ProductoCatalogoItem(int ProductoId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    decimal Precio, bool ControlaStock, int? StockDisponible, bool Activo, double? DistanciaMetros);
internal record PaginaProductosCatalogo(int Total, int Pagina, IReadOnlyList<ProductoCatalogoItem> Items);

internal record DatosProducto(int CategoriaId, string Nombre, string? Descripcion, decimal Precio,
    bool ControlaStock, int? StockDisponible, bool Activo = true);
internal record ProductoItem(int ProductoId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    decimal Precio, bool ControlaStock, int? StockDisponible, bool Activo);

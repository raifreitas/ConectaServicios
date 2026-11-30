namespace ConectaServicios.Api;

internal static class ProductosValidacion
{
    internal static IResult? Validar(DatosProducto datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre) || datos.Nombre.Trim().Length > 120 || datos.Descripcion?.Length > 500
            || datos.Precio <= 0 || datos.Precio > Servicios.PrecioMaximo || decimal.Round(datos.Precio, 2) != datos.Precio
            || (datos.ControlaStock && datos.StockDisponible is null or < 0)
            || (!datos.ControlaStock && datos.StockDisponible is not null))
            return Results.Problem("Revisa nombre, precio y existencias. Indica stock cuando se controla inventario.", statusCode: 400);
        return null;
    }
}

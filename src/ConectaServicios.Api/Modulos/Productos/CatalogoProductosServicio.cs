using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class CatalogoProductosServicio(ReservasDb db)
{
    internal async Task<IResult> Catalogo(string? buscar, int? negocioId, int? pagina, int? comprador,
        double? latitud, double? longitud, string? orden, string? marca, int? articuloId,
        int? radioMetros, bool disponible, CancellationToken ct)
    {
        var page = pagina ?? 1;
        var texto = buscar?.Trim() ?? "";
        var marcaFiltro = DatosPerfil.Opcional(marca);
        var ordenFiltro = DatosPerfil.Opcional(orden)?.ToLowerInvariant();
        if (page is < 1 or > 100000 || texto.Length > 150 || marcaFiltro?.Length > 80 || articuloId is <= 0
            || radioMetros is < 1 or > 5000 || ordenFiltro is not (null or "precio-asc" or "precio-desc" or "cercania"))
            return Results.Problem("Revisa los filtros del catálogo de productos.", statusCode: 400);
        if (!GeografiaCatalogo.UbicacionValida(latitud, longitud))
            return Results.Problem("Envía latitud y longitud válidas para ordenar por distancia.", statusCode: 400);
        if (latitud is null && (ordenFiltro == "cercania" || radioMetros is not null))
            return Results.Problem("Activa tu ubicación para buscar por cercanía o radio.", statusCode: 400);
        const string sql = $"""
            SELECT p.ProductoId,p.NegocioId,p.CategoriaId,p.Nombre,p.Descripcion,p.Precio,p.ControlaStock,p.StockDisponible,p.Activo,
                n.NombreComercial AS Negocio, c.Nombre AS Categoria, contacto.Telefono AS TelefonoWhatsApp,
                COALESCE((SELECT SUM(d.Cantidad) FROM dbo.DetalleReservaProducto d
                    JOIN dbo.ReservaProducto r ON r.ReservaProductoId=d.ReservaProductoId
                    WHERE d.ProductoId=p.ProductoId AND r.Estado='ENTREGADA'),0) AS Ventas,
                COALESCE((SELECT SUM(d.Cantidad) FROM dbo.DetalleReservaProducto d
                    JOIN dbo.ReservaProducto r ON r.ReservaProductoId=d.ReservaProductoId
                    WHERE r.NegocioId=n.NegocioId AND r.Estado='ENTREGADA'),0) AS VentasNegocio,
                CASE WHEN @lat IS NOT NULL THEN {GeografiaCatalogo.DistanciaProducto} END AS DistanciaMetros,
                p.ArticuloId, a.Marca, a.Presentacion
            FROM dbo.Producto p JOIN dbo.Negocio n ON n.NegocioId=p.NegocioId JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId
            JOIN dbo.Categoria c ON c.CategoriaId=p.CategoriaId
            LEFT JOIN dbo.ArticuloCatalogo a ON a.ArticuloId=p.ArticuloId
            OUTER APPLY (SELECT TOP (1) sd.Telefono FROM dbo.Sede sd
                WHERE sd.NegocioId=n.NegocioId AND sd.Activa=1 AND sd.Telefono IS NOT NULL
                ORDER BY sd.EsPrincipal DESC,sd.SedeId) contacto
            WHERE p.Activo=1 AND n.Estado='ACTIVO' AND titular.Estado='ACTIVA' AND (@negocio IS NULL OR p.NegocioId=@negocio)
                AND (@texto=N'' OR CHARINDEX(@texto,p.Nombre)>0
                    OR (a.ArticuloId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM STRING_SPLIT(@texto,N' ') palabra
                        WHERE palabra.value<>N'' AND CHARINDEX(palabra.value,CONCAT(a.Nombre,N' ',a.Marca,N' ',a.Presentacion))=0)))
                AND (@marca IS NULL OR a.Marca=@marca)
                AND (@articulo IS NULL OR p.ArticuloId=@articulo)
                AND (@disponible=0 OR p.ControlaStock=0 OR p.StockDisponible>0)
            """ + "\n" + CompraNegocio.FiltroCatalogo;
        var query = db.Database.SqlQueryRaw<ProductoCatalogoItem>(sql,
            new SqlParameter("@negocio", SqlDbType.Int) { Value = (object?)negocioId ?? DBNull.Value },
            new SqlParameter("@texto", SqlDbType.NVarChar, 150) { Value = texto }, CompraNegocio.Parametro(comprador),
            new SqlParameter("@marca", SqlDbType.NVarChar, 80) { Value = (object?)marcaFiltro ?? DBNull.Value },
            new SqlParameter("@articulo", SqlDbType.Int) { Value = (object?)articuloId ?? DBNull.Value },
            new SqlParameter("@disponible", SqlDbType.Bit) { Value = disponible },
            GeografiaCatalogo.Latitud(latitud), GeografiaCatalogo.Longitud(longitud));
        if (radioMetros is int radio) query = query.Where(p => p.DistanciaMetros <= radio);
        var ordenada = ordenFiltro switch
        {
            "precio-asc" => query.OrderBy(p => p.Precio).ThenBy(p => p.ProductoId),
            "precio-desc" => query.OrderByDescending(p => p.Precio).ThenBy(p => p.ProductoId),
            _ when latitud is not null => query.OrderBy(p => p.DistanciaMetros == null).ThenBy(p => p.DistanciaMetros).ThenBy(p => p.ProductoId),
            _ => query.OrderBy(p => p.ProductoId)
        };
        return Results.Ok(new PaginaProductosCatalogo(await query.CountAsync(ct), page,
            await ordenada.Skip((page - 1) * 20).Take(20).ToListAsync(ct)));
    }

    internal async Task<IResult> Propios(int negocioId, int cuentaId, CancellationToken ct)
    {
        if (!await Negocios.EsPropietario(db, negocioId, cuentaId, ct)) return Results.NotFound();
        return Results.Ok(await db.Productos.AsNoTracking().Where(p => p.NegocioId == negocioId)
            .Select(p => new ProductoItem(p.ProductoId, p.NegocioId, p.CategoriaId, p.Nombre,
                p.Descripcion, p.Precio, p.ControlaStock, p.StockDisponible, p.Activo, p.ArticuloId)).ToListAsync(ct));
    }

    internal async Task<IResult> Guardar(int negocioId, int? id, DatosProducto datos, int cuenta, CancellationToken ct)
    {
        var error = ProductosValidacion.Validar(datos);
        if (error is not null) return error;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await Negocios.BloquearNegocio(db, negocioId, cuenta, ct)) return Results.NotFound();
        if (datos.ArticuloId is int articuloId)
        {
            if (!await db.ArticulosCatalogo.AnyAsync(a => a.ArticuloId == articuloId, ct))
                return Results.Problem("El artículo de referencia no existe.", statusCode: 400);
            if (await db.Productos.AnyAsync(p => p.NegocioId == negocioId && p.ArticuloId == articuloId && p.ProductoId != id, ct))
                return Results.Problem("El negocio ya tiene una oferta para ese artículo.", statusCode: 409);
        }
        if (await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Categoria WITH(HOLDLOCK) WHERE CategoriaId={datos.CategoriaId} AND Ambito IN ('PRODUCTO','AMBOS')
            """).SingleAsync(ct) != 1) return Results.BadRequest();
        int result;
        if (id is null)
        {
            var nuevo = new Producto
            {
                NegocioId = negocioId,
                CategoriaId = datos.CategoriaId,
                ArticuloId = datos.ArticuloId,
                Nombre = datos.Nombre.Trim(),
                Descripcion = DatosPerfil.Opcional(datos.Descripcion),
                Precio = datos.Precio,
                ControlaStock = datos.ControlaStock,
                StockDisponible = datos.StockDisponible,
                Activo = datos.Activo
            };
            db.Productos.Add(nuevo);
            await db.SaveChangesAsync(ct);
            result = nuevo.ProductoId;
        }
        else
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                IF EXISTS(SELECT 1 FROM dbo.Producto p JOIN dbo.DetalleReservaProducto d ON d.ProductoId=p.ProductoId
                    JOIN dbo.ReservaProducto r ON r.ReservaProductoId=d.ReservaProductoId
                    WHERE p.ProductoId={id} AND p.ControlaStock<>{datos.ControlaStock} AND r.Estado='RESERVADA')
                    THROW 51005,N'Hay reservas de producto pendientes de entrega.',1;
                """, ct);
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Producto SET CategoriaId={datos.CategoriaId},Nombre={datos.Nombre.Trim()},Descripcion={DatosPerfil.Opcional(datos.Descripcion)},
                    Precio={datos.Precio},ControlaStock={datos.ControlaStock},StockDisponible={datos.StockDisponible},Activo={datos.Activo},
                    ArticuloId=COALESCE({datos.ArticuloId},ArticuloId)
                WHERE ProductoId={id} AND NegocioId={negocioId}
                """, ct);
            if (changed == 0) return Results.NotFound();
            result = id.Value;
        }
        await tx.CommitAsync(ct);
        return Results.Ok(new { ProductoId = result });
    }
}

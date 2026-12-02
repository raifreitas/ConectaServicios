using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class MapaNegociosServicio(ReservasDb db)
{
    private const string Sedes = """
        FROM dbo.Sede sd
        JOIN dbo.Negocio n ON n.NegocioId=sd.NegocioId AND n.Estado='ACTIVO'
        JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId AND titular.Estado='ACTIVA'
        JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId AND d.CuentaId IS NULL
        """;
    private const string Publicadas = "sd.Activa=1 AND d.Latitud IS NOT NULL AND d.Longitud IS NOT NULL";

    private const string Vinculo = """
        CASE WHEN n.PrestadorId=@comprador THEN 'TITULAR'
            WHEN EXISTS (SELECT 1 FROM dbo.EmpleadoNegocio e
                WHERE e.NegocioId=n.NegocioId AND e.CuentaId=@comprador AND e.Activo=1) THEN 'EMPLEADO'
            ELSE 'NINGUNO' END
        """;

    private const string Coincidencias = """
        SELECT 'PRODUCTO' AS Tipo, p.ProductoId AS ItemId, p.Nombre, c.Nombre AS Categoria, p.Precio
        FROM dbo.Producto p JOIN dbo.Categoria c ON c.CategoriaId=p.CategoriaId
        WHERE p.NegocioId=n.NegocioId AND p.Activo=1
          AND (@articulo IS NULL OR (p.ArticuloId=@articulo AND (p.ControlaStock=0 OR p.StockDisponible>0)))
          AND (@texto=N'' OR CHARINDEX(@texto,p.Nombre)>0 OR CHARINDEX(@texto,n.NombreComercial)>0 OR CHARINDEX(@texto,c.Nombre)>0)
        UNION ALL
        SELECT 'SERVICIO',s.ServicioId,s.Nombre,c.Nombre,s.Precio
        FROM dbo.Servicio s JOIN dbo.Categoria c ON c.CategoriaId=s.CategoriaId
        WHERE s.NegocioId=n.NegocioId AND s.Activo=1 AND @articulo IS NULL
          AND (@texto=N'' OR CHARINDEX(@texto,s.Nombre)>0 OR CHARINDEX(@texto,n.NombreComercial)>0 OR CHARINDEX(@texto,c.Nombre)>0)
          AND
        """ + "\n" + GeografiaCatalogo.ServicioEnSede;

    private static SqlParameter Texto(string valor) => new("@texto", SqlDbType.NVarChar, 150) { Value = valor };
    private static SqlParameter Articulo(int? id) => new("@articulo", SqlDbType.Int) { Value = (object?)id ?? DBNull.Value };

    internal async Task<VentanaNegocios> Listar(double sur, double oeste, double norte, double este, string texto,
        double? latitud, double? longitud, int? radio, int? articuloId, int? comprador, CancellationToken ct)
    {
        const int limite = 100;
        const string sql = $"""
            SELECT sd.SedeId,n.NegocioId,n.NombreComercial AS Nombre,sd.Nombre AS Sede,d.Latitud,d.Longitud,
                   metros.DistanciaMetros, {Vinculo} AS Vinculo, coincidencias.Total AS Coincidencias
            {Sedes}
            CROSS APPLY (VALUES ({GeografiaCatalogo.DistanciaSede})) metros(DistanciaMetros)
            CROSS APPLY (SELECT COUNT(*) AS Total FROM ({Coincidencias}) items) coincidencias
            WHERE {Publicadas} AND d.Latitud BETWEEN @sur AND @norte AND d.Longitud BETWEEN @oeste AND @este
                AND (@radio IS NULL OR metros.DistanciaMetros<=@radio)
                AND ((@texto=N'' AND @articulo IS NULL) OR coincidencias.Total>0)
            """;
        var consulta = db.Database.SqlQueryRaw<PinNegocio>(sql,
            GeografiaCatalogo.Coordenada("@sur", sur), GeografiaCatalogo.Coordenada("@oeste", oeste),
            GeografiaCatalogo.Coordenada("@norte", norte), GeografiaCatalogo.Coordenada("@este", este),
            GeografiaCatalogo.Latitud(latitud), GeografiaCatalogo.Longitud(longitud),
            new SqlParameter("@radio", SqlDbType.Int) { Value = (object?)radio ?? DBNull.Value },
            Texto(texto), Articulo(articuloId), CompraNegocio.Parametro(comprador));
        var filas = await consulta.OrderBy(x => x.DistanciaMetros).ThenBy(x => x.SedeId).Take(limite + 1).ToListAsync(ct);
        bool hayMas = filas.Count > limite;
        if (hayMas) filas.RemoveAt(limite);
        return new VentanaNegocios(filas, hayMas);
    }

    internal async Task<FichaNegocio?> Ficha(int sedeId, string texto, double? latitud, double? longitud,
        int? articuloId, int? comprador, int pagina, CancellationToken ct)
    {
        const int tamano = 20;
        const string filtroSede = " WHERE " + Publicadas + " AND sd.SedeId=@sede";
        var datos = await db.Database.SqlQueryRaw<DatosSedeMapa>($"""
            SELECT sd.SedeId,n.NegocioId,n.NombreComercial AS Nombre,sd.Nombre AS Sede,d.Linea AS Direccion,n.Descripcion,
                   {Vinculo} AS Vinculo, {GeografiaCatalogo.DistanciaSede} AS DistanciaMetros,
                   CONVERT(bit, CASE WHEN EXISTS (SELECT 1 FROM dbo.Imagen i WHERE i.Tipo='NEGOCIO' AND i.EntidadId=n.NegocioId)
                           THEN 1 ELSE 0 END) AS TieneLogo
            {Sedes}{filtroSede}
            """, new SqlParameter("@sede", sedeId), GeografiaCatalogo.Latitud(latitud), GeografiaCatalogo.Longitud(longitud),
            CompraNegocio.Parametro(comprador)).SingleOrDefaultAsync(ct);
        if (datos is null) return null;

        var oferta = db.Database.SqlQueryRaw<OfertaSede>($"""
            SELECT items.Tipo,items.ItemId,items.Nombre,items.Categoria,items.Precio
            {Sedes} CROSS APPLY ({Coincidencias}) items{filtroSede}
            """, new SqlParameter("@sede", sedeId), Texto(texto), Articulo(articuloId));
        var total = await oferta.CountAsync(ct);
        var categorias = await oferta.Select(x => x.Categoria).Distinct().OrderBy(x => x).ToListAsync(ct);
        var items = await oferta.OrderBy(x => x.Nombre).ThenBy(x => x.Tipo).ThenBy(x => x.ItemId)
            .Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);
        return new FichaNegocio(datos.SedeId, datos.NegocioId, datos.Nombre, datos.Sede, datos.Direccion, datos.Descripcion,
            datos.Vinculo, datos.DistanciaMetros, datos.TieneLogo ? $"/api/imagenes/negocios/{datos.NegocioId}" : null,
            categorias, items, total, pagina, tamano);
    }
}

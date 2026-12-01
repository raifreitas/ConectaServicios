using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace ConectaServicios.Api;

internal record UbicacionCatalogo(int ItemId, int NegocioId, int SedeId, string Nombre, string Negocio,
    string Sede, string Direccion, decimal? Latitud, decimal? Longitud, decimal Precio);
internal record PaginaMapa(IReadOnlyList<UbicacionCatalogo> Items, int Total, int Pagina, int TamanoPagina);
internal record SedeRecojoPublica(int SedeId,string Nombre,string Direccion);

internal static class MapaEndpoints
{
    internal static void MapMapa(this WebApplication app)
    {
        app.MapGet("/api/catalogo/mapa", Buscar)
            .WithTags("Mapa del catálogo").Produces<PaginaMapa>().ProducesProblem(400);
        app.MapGet("/api/catalogo/negocios/{negocioId:int}/sedes-recojo", SedesRecojo)
            .WithTags("Mapa del catálogo").Produces<IReadOnlyList<SedeRecojoPublica>>().Produces(404);
    }

    private static async Task<IResult> SedesRecojo(int negocioId, HttpContext contexto, ReservasDb db, CancellationToken ct)
    {
        if (await CompraNegocio.Vinculada(db, CompraNegocio.Comprador(contexto), negocioId, null, ct))
            return Results.NotFound();
        var sites=await db.Database.SqlQuery<SedeRecojoPublica>($"""
            SELECT sd.SedeId,sd.Nombre,d.Linea AS Direccion FROM dbo.Sede sd
            JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
            JOIN dbo.Negocio n ON n.NegocioId=sd.NegocioId
            JOIN dbo.Cuenta c ON c.CuentaId=n.PrestadorId
            WHERE sd.NegocioId={negocioId} AND sd.Activa=1 AND n.Estado='ACTIVO' AND c.Estado='ACTIVA'
            """).ToListAsync(ct);
        return Results.Ok(sites);
    }

    private static async Task<IResult> Buscar(string? tipo, string? buscar, int? pagina, double? latitud, double? longitud,
        int? radioMetros, HttpContext contexto, ReservasDb db, CancellationToken ct)
    {
        const int pageSize = 50;
        var comprador = CompraNegocio.Comprador(contexto);
        var kind = tipo?.Trim().ToLowerInvariant() ?? "servicios";
        var query = buscar?.Trim() ?? "";
        int page = pagina ?? 1;
        if (kind is not ("servicios" or "productos") || query.Length > 150 || page is < 1 or > 100000)
            return Results.Problem("Indica servicios o productos, búsqueda de hasta 150 caracteres y una página válida.", statusCode: 400);
        if (latitud is null && longitud is null && radioMetros is null)
            return Results.Ok(new PaginaMapa([], 0, page, pageSize));
        if (latitud is not double latitude || !double.IsFinite(latitude) || latitude is < -90 or > 90
            || longitud is not double longitude || !double.IsFinite(longitude) || longitude is < -180 or > 180
            || radioMetros is not int radius || radius is not (10 or 30 or 50 or 100 or 500 or 1000 or 5000))
            return Results.Problem("Envía latitud y longitud válidas junto con radioMetros de 10, 30, 50, 100, 500, 1000 o 5000.", statusCode: 400);
        // Only commercial premises are joined. Customer addresses never enter this projection.
        string table = kind == "servicios" ? "Servicio" : "Producto";
        string key = kind == "servicios" ? "ServicioId" : "ProductoId";
        string serviceSite = kind == "servicios" ? """
            AND EXISTS (SELECT 1 FROM dbo.ProfesionalServicio ps
                JOIN dbo.Profesional p ON p.ProfesionalId=ps.ProfesionalId
                JOIN dbo.Horario h ON h.ProfesionalId=p.ProfesionalId
                LEFT JOIN dbo.Cuenta cp ON cp.CuentaId=p.CuentaId
                WHERE ps.ServicioId=i.ServicioId AND p.NegocioId=n.NegocioId AND p.Activo=1
                AND (p.CuentaId IS NULL OR cp.Estado='ACTIVA') AND h.SedeId=sd.SedeId
                AND (h.VigenciaHasta IS NULL OR h.VigenciaHasta>=CONVERT(date,DATEADD(hour,-5,SYSUTCDATETIME()))))
            """ : "";
        string from = $"""
            FROM dbo.{table} i JOIN dbo.Negocio n ON n.NegocioId=i.NegocioId
            JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId
            JOIN dbo.Categoria c ON c.CategoriaId=i.CategoriaId
            JOIN dbo.Sede sd ON sd.NegocioId=n.NegocioId
            JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
            WHERE i.Activo=1 AND n.Estado='ACTIVO' AND titular.Estado='ACTIVA' AND sd.Activa=1
            AND d.DistritoId='160101'
            AND CASE WHEN d.Latitud IS NOT NULL AND d.Longitud IS NOT NULL THEN
                geography::Point(CONVERT(float,d.Latitud),CONVERT(float,d.Longitud),4326)
                    .STDistance(geography::Point(@lat,@lon,4326)) END <= @radio
            AND (@texto=N'' OR CHARINDEX(@texto,i.Nombre)>0 OR CHARINDEX(@texto,n.NombreComercial)>0 OR CHARINDEX(@texto,c.Nombre)>0)
            {serviceSite}
            {CompraNegocio.FiltroCatalogo}
            """;
        SqlParameter[] Parameters() => [
            new("@texto",SqlDbType.NVarChar,150) { Value=query },
            new("@lat",SqlDbType.Float) { Value=latitude },
            new("@lon",SqlDbType.Float) { Value=longitude },
            new("@radio",SqlDbType.Int) { Value=radius }, CompraNegocio.Parametro(comprador)];
        string countSql = "SELECT COUNT(*) AS Value " + from;
        string itemsSql = $"""
            SELECT i.{key} AS ItemId,n.NegocioId,sd.SedeId,i.Nombre,n.NombreComercial AS Negocio,
                sd.Nombre AS Sede,d.Linea AS Direccion,d.Latitud,d.Longitud,i.Precio
            {from}
            """;
        // Identifiers above come exclusively from the two fixed literals; user text is a SQL parameter.
        int total = await db.Database.SqlQueryRaw<int>(countSql,Parameters()).SingleAsync(ct);
        var items = await db.Database.SqlQueryRaw<UbicacionCatalogo>(itemsSql,Parameters()).OrderBy(x => x.Nombre).ThenBy(x => x.ItemId).ThenBy(x => x.SedeId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Results.Ok(new PaginaMapa(items, total, page, pageSize));
    }
}

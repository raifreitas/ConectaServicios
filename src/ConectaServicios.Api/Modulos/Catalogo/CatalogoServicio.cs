using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class CatalogoServicio(ReservasDb db)
{
    internal async Task<PaginaCatalogo> Buscar(string texto, int? categoriaId, int? negocioId, decimal? precioMin,
        decimal? precioMax, int? comprador, double? latitud, double? longitud, int pagina, int tamanoPagina, CancellationToken ct)
    {
        const string filtros = """
            FROM dbo.Servicio s
            JOIN dbo.Negocio n ON n.NegocioId=s.NegocioId
            JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId
            JOIN dbo.Categoria c ON c.CategoriaId=s.CategoriaId
            WHERE s.Activo=1 AND n.Estado='ACTIVO' AND titular.Estado='ACTIVA'
              AND EXISTS (SELECT 1 FROM dbo.Sede sd JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
                          WHERE sd.NegocioId=n.NegocioId AND sd.Activa=1 AND d.DistritoId='160101')
              AND (@texto=N'' OR CHARINDEX(@texto,s.Nombre)>0 OR CHARINDEX(@texto,n.NombreComercial)>0 OR CHARINDEX(@texto,c.Nombre)>0)
              AND (@categoriaId IS NULL OR s.CategoriaId=@categoriaId)
              AND (@negocioId IS NULL OR s.NegocioId=@negocioId)
              AND (@precioMin IS NULL OR s.Precio>=@precioMin)
              AND (@precioMax IS NULL OR s.Precio<=@precioMax)
            """ + "\n" + CompraNegocio.FiltroCatalogo;
        object[] parametros = [
            new SqlParameter("@texto", SqlDbType.NVarChar, 150) { Value = texto },
            new SqlParameter("@categoriaId", SqlDbType.Int) { Value = (object?)categoriaId ?? DBNull.Value },
            new SqlParameter("@negocioId", SqlDbType.Int) { Value = (object?)negocioId ?? DBNull.Value },
            new SqlParameter("@precioMin", SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = (object?)precioMin ?? DBNull.Value },
            new SqlParameter("@precioMax", SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = (object?)precioMax ?? DBNull.Value },
            CompraNegocio.Parametro(comprador)
        ];
        var total = await db.Database.SqlQueryRaw<int>($"SELECT COUNT(*) AS Value {filtros}", parametros).SingleAsync(ct);
        const string seleccion = $"""
            SELECT s.ServicioId,s.NegocioId,s.CategoriaId,s.Nombre,s.Descripcion,n.NombreComercial AS Negocio,
                c.Nombre AS Categoria,s.Precio,s.DuracionMinutos,s.AdmiteDomicilio,
                CASE WHEN @lat IS NOT NULL THEN {GeografiaCatalogo.DistanciaServicio} END AS DistanciaMetros
            """ + "\n" + filtros;
        var consulta = db.Database.SqlQueryRaw<ServicioDisponible>(seleccion,
            [.. parametros, GeografiaCatalogo.Latitud(latitud), GeografiaCatalogo.Longitud(longitud)]);
        var ordenada = latitud is null ? consulta.OrderBy(s => s.Nombre)
            : consulta.OrderBy(s => s.DistanciaMetros == null).ThenBy(s => s.DistanciaMetros).ThenBy(s => s.Nombre);
        var items = await ordenada.ThenBy(s => s.Precio).ThenBy(s => s.ServicioId)
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToListAsync(ct);
        return new PaginaCatalogo(items, total, pagina, tamanoPagina);
    }

    internal Task<ServicioDisponible?> Detalle(int id, int? comprador, CancellationToken ct) =>
        db.Database.SqlQueryRaw<ServicioDisponible>("""
            SELECT s.ServicioId,s.NegocioId,s.CategoriaId,s.Nombre,s.Descripcion,n.NombreComercial AS Negocio,
                c.Nombre AS Categoria,s.Precio,s.DuracionMinutos,s.AdmiteDomicilio,CAST(NULL AS float) AS DistanciaMetros
            FROM dbo.Servicio s
            JOIN dbo.Negocio n ON n.NegocioId=s.NegocioId
            JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId
            JOIN dbo.Categoria c ON c.CategoriaId=s.CategoriaId
            WHERE s.ServicioId=@id AND s.Activo=1 AND n.Estado='ACTIVO' AND titular.Estado='ACTIVA'
              AND EXISTS (SELECT 1 FROM dbo.Sede sd JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
                          WHERE sd.NegocioId=n.NegocioId AND sd.Activa=1 AND d.DistritoId='160101')
            """ + "\n" + CompraNegocio.FiltroCatalogo, new SqlParameter("@id", id), CompraNegocio.Parametro(comprador)).SingleOrDefaultAsync(ct);

    internal Task<List<TurnoDisponible>> ListarTurnos(int id, CancellationToken ct)
    {
        const string sql = """
            SELECT t.TurnoId, CONCAT_WS(N' ', COALESCE(cp.Nombres, p.Nombres), COALESCE(cp.ApellidoPaterno, p.ApellidoPaterno),
                   COALESCE(cp.ApellidoMaterno, p.ApellidoMaterno)) AS Profesional,
                   sd.Nombre AS Sede, d.Linea AS Direccion, TODATETIMEOFFSET(t.FechaHoraInicioUtc, '+00:00') AS InicioUtc,
                   TODATETIMEOFFSET(t.FechaHoraFinUtc, '+00:00') AS FinUtc
            """ + "\n" + Catalogo.DesdeTurnosDisponibles + "\nORDER BY t.FechaHoraInicioUtc, t.TurnoId";
        return db.Database.SqlQueryRaw<TurnoDisponible>(sql, new SqlParameter("@servicio", id)).ToListAsync(ct);
    }
}

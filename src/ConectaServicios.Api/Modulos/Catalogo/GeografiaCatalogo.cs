using System.Data;
using Microsoft.Data.SqlClient;

namespace ConectaServicios.Api;

internal static class GeografiaCatalogo
{
    internal const string DistanciaSede = """
        CASE WHEN @lat IS NOT NULL AND @lon IS NOT NULL AND d.Latitud IS NOT NULL AND d.Longitud IS NOT NULL THEN
            geography::Point(CONVERT(float,d.Latitud),CONVERT(float,d.Longitud),4326)
                .STDistance(geography::Point(@lat,@lon,4326)) END
        """;

    internal const string ServicioEnSede = """
        EXISTS (SELECT 1 FROM dbo.ProfesionalServicio ps
            JOIN dbo.Profesional p ON p.ProfesionalId=ps.ProfesionalId
            JOIN dbo.Horario h ON h.ProfesionalId=p.ProfesionalId
            LEFT JOIN dbo.Cuenta cp ON cp.CuentaId=p.CuentaId
            CROSS APPLY (VALUES (CONVERT(date, DATEADD(hour,-5,SYSUTCDATETIME())))) calendario(Hoy)
            WHERE ps.ServicioId=s.ServicioId AND p.NegocioId=n.NegocioId AND p.Activo=1
              AND (p.CuentaId IS NULL OR cp.Estado='ACTIVA') AND h.SedeId=sd.SedeId
              AND h.VigenciaDesde<=calendario.Hoy AND (h.VigenciaHasta IS NULL OR h.VigenciaHasta>=calendario.Hoy))
        """;

    private const string SedesDelNegocio = """
        FROM dbo.Sede sd JOIN dbo.Direccion d ON d.DireccionId=sd.DireccionId
        WHERE sd.NegocioId=n.NegocioId AND sd.Activa=1 AND d.CuentaId IS NULL
        """;

    internal const string DistanciaProducto = "(SELECT MIN(" + DistanciaSede + ") " + SedesDelNegocio + ")";
    internal const string DistanciaServicio = "(SELECT MIN(" + DistanciaSede + ") " + SedesDelNegocio
        + " AND d.DistritoId='160101' AND " + ServicioEnSede + ")";

    internal static bool UbicacionValida(double? latitud, double? longitud) =>
        latitud is null && longitud is null
        || latitud is double lat && double.IsFinite(lat) && lat is >= -90 and <= 90
        && longitud is double lon && double.IsFinite(lon) && lon is >= -180 and <= 180;

    internal static SqlParameter Latitud(double? valor) => Coordenada("@lat", valor);
    internal static SqlParameter Longitud(double? valor) => Coordenada("@lon", valor);
    internal static SqlParameter Coordenada(string nombre, double? valor) =>
        new(nombre, SqlDbType.Float) { Value = (object?)valor ?? DBNull.Value };
}

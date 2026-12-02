using System.Globalization;

namespace ConectaServicios.Cliente;

internal sealed record LimitesMapa(double Sur, double Oeste, double Norte, double Este);
internal sealed record PinNegocio(int SedeId, int NegocioId, string Nombre, string Sede,
    decimal Latitud, decimal Longitud, double? DistanciaMetros, string Vinculo, int Coincidencias);
internal sealed record VentanaNegocios(PinNegocio[] Sedes, bool HayMas);
internal sealed record OfertaSede(string Tipo, int ItemId, string Nombre, string Categoria, decimal Precio);
internal sealed record FichaNegocio(int SedeId, int NegocioId, string Nombre, string Sede, string Direccion,
    string? Descripcion, string Vinculo, double? DistanciaMetros, string? LogoUrl,
    string[] Categorias, OfertaSede[] Items, int Total, int Pagina, int TamanoPagina)
{
    internal string? Etiqueta => Vinculo switch { "TITULAR" => "Tu negocio", "EMPLEADO" => "Colaboras aquí", _ => null };
}

// La pantalla de producto todavía consulta las ubicaciones por artículo.
internal sealed record MapLocation(int ItemId, int NegocioId, int SedeId, string Nombre, string Negocio,
    string Sede, string Direccion, decimal? Latitud, decimal? Longitud, decimal Precio);
internal sealed record MapResults(MapLocation[] Items, int Total, int Pagina, int TamanoPagina);

public sealed partial class ApiClient
{
    internal Task<VentanaNegocios> MapBusinessesAsync(LimitesMapa area, string texto, Location? ubicacion, int? radio, CancellationToken ct, int? articuloId)
    {
        string ventana = FormattableString.Invariant($"sur={area.Sur}&oeste={area.Oeste}&norte={area.Norte}&este={area.Este}");
        string filtroRadio = radio is null ? "" : "&radioMetros=" + radio.Value.ToString(CultureInfo.InvariantCulture);
        return RequestAsync<VentanaNegocios>(HttpMethod.Get,
            $"api/catalogo/mapa/sedes?{ventana}&buscar={Uri.EscapeDataString(texto)}{LocationQuery(ubicacion)}{filtroRadio}{ArticleQuery(articuloId)}",
            authenticated: SignedIn, ct: ct);
    }

    internal Task<FichaNegocio> BusinessSiteAsync(int sedeId, string texto, Location? ubicacion, int pagina, CancellationToken ct, int? articuloId = null) =>
        RequestAsync<FichaNegocio>(HttpMethod.Get,
            $"api/catalogo/mapa/sedes/{sedeId}?buscar={Uri.EscapeDataString(texto)}&pagina={pagina}{LocationQuery(ubicacion)}{ArticleQuery(articuloId)}",
            authenticated: SignedIn, ct: ct);

    internal Task<byte[]> ReadBusinessLogoAsync(int negocioId, CancellationToken ct) =>
        http.GetByteArrayAsync(ImageUri("negocios", negocioId), ct);

    private static string LocationQuery(Location? ubicacion) => ubicacion is null ? ""
        : FormattableString.Invariant($"&latitud={ubicacion.Latitude}&longitud={ubicacion.Longitude}");

    private static string ArticleQuery(int? articleId) => articleId is null ? "" : $"&articuloId={articleId}";
}

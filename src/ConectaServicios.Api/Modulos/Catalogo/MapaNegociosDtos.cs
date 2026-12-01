namespace ConectaServicios.Api;

internal sealed record PinNegocio(int SedeId, int NegocioId, string Nombre, string Sede,
    decimal Latitud, decimal Longitud, double? DistanciaMetros, string Vinculo, int Coincidencias);
internal sealed record VentanaNegocios(IReadOnlyList<PinNegocio> Sedes, bool HayMas);
internal sealed record DatosSedeMapa(int SedeId, int NegocioId, string Nombre, string Sede, string Direccion,
    string? Descripcion, string Vinculo, double? DistanciaMetros, bool TieneLogo);
internal sealed record OfertaSede(string Tipo, int ItemId, string Nombre, string Categoria, decimal Precio);
internal sealed record FichaNegocio(int SedeId, int NegocioId, string Nombre, string Sede, string Direccion,
    string? Descripcion, string Vinculo, double? DistanciaMetros, string? LogoUrl,
    IReadOnlyList<string> Categorias, IReadOnlyList<OfertaSede> Items, int Total, int Pagina, int TamanoPagina);

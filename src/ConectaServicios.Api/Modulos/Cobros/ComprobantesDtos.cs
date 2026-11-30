namespace ConectaServicios.Api;

internal record EmitirComprobante(string Serie, string ReceptorTipoDocumento, string ReceptorNumeroDocumento, string ReceptorNombre);
internal record EmisorComprobante(string? Ruc, string Nombre);
internal record ComprobanteItem(int ComprobanteId, int PagoId, string TipoComprobante, string Serie, int Correlativo,
    string EmisorRuc, string EmisorRazonSocial, string ReceptorTipoDocumento, string ReceptorNumeroDocumento,
    string ReceptorNombre, DateTimeOffset FechaEmisionUtc, bool Simulado)
{
    public string Aviso => Simulado ? "SIMULACIÓN LOCAL — SIN VALIDEZ TRIBUTARIA" : "";
}

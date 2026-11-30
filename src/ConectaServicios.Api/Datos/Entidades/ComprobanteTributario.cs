namespace ConectaServicios.Api;

internal sealed class ComprobanteTributario
{
    public int ComprobanteId { get; set; }
    public int PagoId { get; set; }
    public required string TipoComprobante { get; set; }
    public required string Serie { get; set; }
    public int Correlativo { get; set; }
    public required string EmisorRuc { get; set; }
    public required string EmisorRazonSocial { get; set; }
    public required string ReceptorTipoDocumento { get; set; }
    public required string ReceptorNumeroDocumento { get; set; }
    public required string ReceptorNombre { get; set; }
    public DateTime FechaEmisionUtc { get; set; }
    public bool Simulado { get; set; }
}

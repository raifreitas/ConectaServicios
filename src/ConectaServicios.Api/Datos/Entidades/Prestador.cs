namespace ConectaServicios.Api;

internal sealed class Prestador
{
    public int CuentaId { get; set; }
    public required string TipoPrestador { get; set; }
    public string? TipoDocumento { get; set; }
    public string? NumeroDocumento { get; set; }
    public string? Ruc { get; set; }
    public string? RazonSocial { get; set; }
    public DateTime FechaAltaUtc { get; set; }
    public string EstadoSolicitud { get; set; } = "PENDIENTE";
    public DateTime? FechaRevisionUtc { get; set; }
    public int? AdministradorRevisionId { get; set; }
    public string? MotivoRevision { get; set; }
}

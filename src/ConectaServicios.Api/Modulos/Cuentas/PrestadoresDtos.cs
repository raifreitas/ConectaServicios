namespace ConectaServicios.Api;

internal record DatosPrestador(string TipoPrestador, string? TipoDocumento, string? NumeroDocumento, string? Ruc, string? RazonSocial);
internal record PerfilPrestador(int CuentaId, string TipoPrestador, string? TipoDocumento, string? NumeroDocumento,
    string? Ruc, string? RazonSocial, DateTimeOffset FechaAltaUtc);

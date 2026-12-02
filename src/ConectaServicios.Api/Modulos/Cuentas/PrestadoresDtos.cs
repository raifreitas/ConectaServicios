namespace ConectaServicios.Api;

internal record DatosPrestador(string TipoPrestador, string? TipoDocumento, string? NumeroDocumento, string? Ruc, string? RazonSocial,
    bool AceptaCondicionesVendedor = false, bool AceptaPublicacion = false, bool AceptaPedidos = false);
internal record PerfilPrestador(int CuentaId, string TipoPrestador, string? TipoDocumento, string? NumeroDocumento,
    string? Ruc, string? RazonSocial, DateTimeOffset FechaAltaUtc);

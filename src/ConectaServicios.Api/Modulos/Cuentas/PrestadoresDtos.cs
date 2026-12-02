namespace ConectaServicios.Api;

internal record DatosPrestador(string TipoPrestador, string? TipoDocumento, string? NumeroDocumento, string? Ruc, string? RazonSocial,
    bool AceptaCondicionesVendedor = false, bool AceptaPublicacion = false, bool AceptaPedidos = false);
internal record PerfilPrestador(int CuentaId, string TipoPrestador, string? TipoDocumento, string? NumeroDocumento,
    string? Ruc, string? RazonSocial, DateTimeOffset FechaAltaUtc);
internal record SolicitudPrestador(string EstadoSolicitud, DateTimeOffset FechaSolicitudUtc,
    DateTimeOffset? FechaRevisionUtc, string? MotivoRevision);
internal record SolicitudPrestadorPendiente(PerfilPrestador Perfil, string Correo, string Nombres, string ApellidoPaterno);
internal record RechazarSolicitudPrestador(string? Motivo);

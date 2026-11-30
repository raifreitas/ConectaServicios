namespace ConectaServicios.Api;

internal record AsignarAdministrador(int CuentaId);
internal record PerfilAdministrador(int CuentaId, string Correo, string Nombres, string ApellidoPaterno,
    DateTimeOffset FechaAsignacionUtc, int? AsignadoPorCuentaId);

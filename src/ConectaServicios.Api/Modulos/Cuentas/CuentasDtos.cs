namespace ConectaServicios.Api;

internal record EditarPerfil(string Correo, string Nombres, string ApellidoPaterno, string? ApellidoMaterno, string? Telefono);
internal record PerfilCuenta(int CuentaId, string Correo, string Nombres, string ApellidoPaterno,
    string? ApellidoMaterno, string? Telefono, string Estado, bool EsCliente, bool EsPrestador, bool EsAdministrador);

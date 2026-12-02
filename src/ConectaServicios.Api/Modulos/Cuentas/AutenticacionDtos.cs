namespace ConectaServicios.Api;

internal record Registro(string Correo, string Contrasena, string Nombres, string ApellidoPaterno, string? ApellidoMaterno,
    bool AceptaTerminos = false, bool AceptaPrivacidad = false);
internal record Login(string Correo, string Contrasena);
internal record Sesion(string AccessToken, int ExpiresIn, string TokenType);

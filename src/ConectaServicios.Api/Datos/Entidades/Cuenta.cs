namespace ConectaServicios.Api;

internal sealed class Cuenta
{
    public int CuentaId { get; set; }
    public required string Correo { get; set; }
    public string ContrasenaHash { get; set; } = "";
    public required string Nombres { get; set; }
    public required string ApellidoPaterno { get; set; }
    public string? ApellidoMaterno { get; set; }
    public string? Telefono { get; set; }
    public DateTime FechaRegistroUtc { get; set; }
    public string Estado { get; set; } = "ACTIVA";
}

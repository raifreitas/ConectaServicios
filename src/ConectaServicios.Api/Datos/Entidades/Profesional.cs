namespace ConectaServicios.Api;

internal sealed class Profesional
{
    public int ProfesionalId { get; set; }
    public int NegocioId { get; set; }
    public int? CuentaId { get; set; }
    public string? Nombres { get; set; }
    public string? ApellidoPaterno { get; set; }
    public string? ApellidoMaterno { get; set; }
    public bool Activo { get; set; }
}

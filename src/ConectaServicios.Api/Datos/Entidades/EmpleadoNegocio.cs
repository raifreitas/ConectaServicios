namespace ConectaServicios.Api;
internal sealed class EmpleadoNegocio
{
    public int NegocioId { get; set; }
    public int CuentaId { get; set; }
    public string Rol { get; set; } = "";
    public bool Activo { get; set; }
    public DateTime FechaAltaUtc { get; set; }
}

namespace ConectaServicios.Api;
internal sealed class HistorialEmpleadoNegocio
{
    public int HistorialId { get; set; }
    public int NegocioId { get; set; }
    public int EmpleadoId { get; set; }
    public int ActorId { get; set; }
    public string Rol { get; set; } = "";
    public bool Activo { get; set; }
    public DateTime FechaCambioUtc { get; set; }
}

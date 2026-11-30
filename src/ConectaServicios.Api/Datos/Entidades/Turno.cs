namespace ConectaServicios.Api;

internal sealed class Turno
{
    public int TurnoId { get; set; }
    public int HorarioId { get; set; }
    public DateTime FechaHoraInicioUtc { get; set; }
    public DateTime FechaHoraFinUtc { get; set; }
    public string? MotivoBloqueo { get; set; }
}

namespace ConectaServicios.Api;

internal sealed class Horario
{
    public int HorarioId { get; set; }
    public int ProfesionalId { get; set; }
    public int SedeId { get; set; }
    public byte DiaSemana { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public DateOnly VigenciaDesde { get; set; }
    public DateOnly? VigenciaHasta { get; set; }
}

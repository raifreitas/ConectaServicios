namespace ConectaServicios.Api;

internal record DatosHorario(int ProfesionalId, int SedeId, byte DiaSemana, TimeOnly HoraInicio, TimeOnly HoraFin,
    DateOnly VigenciaDesde, DateOnly? VigenciaHasta);
internal record HorarioItem(int HorarioId, int ProfesionalId, int SedeId, byte DiaSemana, TimeOnly HoraInicio,
    TimeOnly HoraFin, DateOnly VigenciaDesde, DateOnly? VigenciaHasta);
internal record GenerarTurnos(int ServicioId, DateOnly Desde, DateOnly Hasta);
internal record BloquearTurno(string? Motivo);
internal record ContextoHorario(int ProfesionalId, byte DiaSemana, TimeOnly HoraInicio, TimeOnly HoraFin,
    DateOnly VigenciaDesde, DateOnly? VigenciaHasta, short DuracionMinutos);
internal record TurnoAgenda(int TurnoId, int ProfesionalId, string Profesional, string Sede, string Direccion,
    DateTimeOffset InicioUtc, DateTimeOffset FinUtc, string Estado);

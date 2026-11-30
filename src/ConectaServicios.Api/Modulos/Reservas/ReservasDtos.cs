namespace ConectaServicios.Api;

internal record NuevaReserva(int ServicioId, int TurnoId, int? DireccionId = null);
internal record ReservaCliente(int ReservaId, string Servicio, string Profesional, string Sede, DateTimeOffset InicioUtc,
    decimal PrecioAcordado, string Estado, byte[] Version, int? DireccionId, string Modalidad, int TurnoId, int ServicioId, int ProfesionalId);
internal record CambioReserva(string Estado, byte[] Version, string? Motivo);
internal record ReservaControl(int ClienteId, int PrestadorId, int NegocioId, string Estado, byte[] Version, DateTime InicioUtc);
internal record EventoReserva(int HistorialId, string Estado, int? CuentaId, DateTimeOffset FechaCambioUtc, string? Motivo);

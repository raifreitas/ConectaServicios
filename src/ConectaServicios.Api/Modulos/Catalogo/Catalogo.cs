namespace ConectaServicios.Api;

internal static class Catalogo
{
    // La lectura y el alta comparten los criterios de disponibilidad y la zona de atención.
    internal const string DesdeTurnosDisponibles = """
        FROM dbo.Turno t
        JOIN dbo.Horario h ON h.HorarioId = t.HorarioId
        JOIN dbo.Profesional p ON p.ProfesionalId = h.ProfesionalId
        LEFT JOIN dbo.Cuenta cp ON cp.CuentaId = p.CuentaId
        JOIN dbo.ProfesionalServicio ps ON ps.ProfesionalId = p.ProfesionalId
        JOIN dbo.Servicio s ON s.ServicioId = ps.ServicioId AND s.NegocioId = p.NegocioId
        JOIN dbo.Sede sd ON sd.SedeId = h.SedeId AND sd.NegocioId = s.NegocioId
        JOIN dbo.Direccion d ON d.DireccionId = sd.DireccionId
        JOIN dbo.Negocio n ON n.NegocioId = s.NegocioId
        JOIN dbo.Cuenta titular ON titular.CuentaId = n.PrestadorId
        WHERE s.ServicioId = @servicio AND s.Activo = 1 AND n.Estado = 'ACTIVO' AND titular.Estado = 'ACTIVA'
          AND sd.Activa = 1 AND p.Activo = 1 AND (cp.CuentaId IS NULL OR cp.Estado = 'ACTIVA')
          AND d.DistritoId = '160101' AND t.MotivoBloqueo IS NULL
          AND t.FechaHoraInicioUtc > SYSUTCDATETIME()
          AND DATEADD(minute, s.DuracionMinutos, t.FechaHoraInicioUtc) = t.FechaHoraFinUtc
          AND NOT EXISTS (SELECT 1 FROM dbo.Reserva ocupada WHERE ocupada.TurnoId = t.TurnoId
              AND ocupada.Estado IN ('PENDIENTE','CONFIRMADA','ATENDIDA'))
        """;
}

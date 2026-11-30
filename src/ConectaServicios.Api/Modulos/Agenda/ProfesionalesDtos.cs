namespace ConectaServicios.Api;

internal record DatosProfesional(int? CuentaId, string? Nombres, string? ApellidoPaterno, string? ApellidoMaterno, bool Activo = true);
internal record ProfesionalItem(int ProfesionalId, int NegocioId, int? CuentaId, string Nombres,
    string ApellidoPaterno, string? ApellidoMaterno, bool Activo);

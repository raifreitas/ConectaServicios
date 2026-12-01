namespace ConectaServicios.Api;

internal record SolicitarPago(int? ReservaId, int? ReservaProductoId, string MetodoPago, Guid ClaveOperacion);
internal record NotificacionSimulada(Guid EventoId, string? NumeroTarjeta);
internal record SolicitarReembolso(string Motivo);
internal record PagoItem(int PagoId, int? ReservaId, int? ReservaProductoId, decimal Monto, string MetodoPago,
    string Estado, string? ReferenciaPasarela, DateTimeOffset FechaPagoUtc, DateTimeOffset? FechaEstadoUtc, bool Simulado);
internal record OrigenPago(int ClienteId, int PrestadorId, decimal Monto, string Estado);
internal record EventoPagoItem(Guid EventoId, int PagoId, string Resultado, int CuentaId, DateTime FechaUtc);
internal record ReembolsoItem(int ReembolsoId, int PagoId, decimal Monto, string Motivo, DateTime FechaUtc);

namespace ConectaServicios.Cliente;

internal sealed record PaymentOrigin(int? BookingId, int? OrderId, string Title, decimal Amount, string State)
{
    internal static PaymentOrigin From(Booking booking) =>
        new(booking.ReservaId, null, $"Reserva #{booking.ReservaId} · {booking.Servicio}", booking.PrecioAcordado, booking.Estado);

    internal static PaymentOrigin From(OrderItem order) =>
        new(null, order.ReservaProductoId, $"Pedido #{order.ReservaProductoId}", order.Total, order.Estado);

    internal bool CanPay => BookingId.HasValue
        ? State is "CONFIRMADA" or "ATENDIDA"
        : State is "RESERVADA" or "ENTREGADA";

    internal string ReturnText => BookingId.HasValue ? "Volver a Mis reservas" : "Volver a Mis pedidos";

    internal PaymentItem? Find(IEnumerable<PaymentItem> payments) => payments
        .Where(p => p.ReservaId == BookingId && p.ReservaProductoId == OrderId)
        .OrderByDescending(p => p.Estado == "APROBADO")
        .ThenByDescending(p => p.Estado == "PENDIENTE")
        .ThenByDescending(p => p.PagoId)
        .FirstOrDefault();

    internal async Task<bool> CanStillPayAsync(ApiClient api)
    {
        if (BookingId is int id)
            return (await api.MyBookingsAsync(default)).Any(x => x.ReservaId == id && From(x).CanPay);
        return (await api.MyOrdersAsync(default)).Any(x => x.ReservaProductoId == OrderId && From(x).CanPay);
    }

    internal static string PaymentStatus(PaymentItem payment) => payment.Estado switch
    {
        "APROBADO" => "Pago aprobado",
        "RECHAZADO" => "Pago rechazado",
        "REEMBOLSADO" => "Pago reembolsado",
        _ => "Pago pendiente"
    };
}

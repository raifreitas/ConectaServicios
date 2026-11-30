using System.ComponentModel;
using System.Net;

namespace ConectaServicios.Cliente;

internal sealed class PagoViewModel(ApiClient api, PaymentOrigin origin) : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllProperties = new(string.Empty);
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);

    private PaymentRequest? creation;
    private PaymentEvent? simulation;
    private PaymentItem? payment;
    private bool initialized;
    private bool choosingNewAttempt;
    private bool unavailable;
    private bool canPay = origin.CanPay;
    private int revision;

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Amount => Ui.Price(payment?.Monto ?? origin.Amount);
    public string? Detail => payment is null ? null : $"Pago #{payment.PagoId} · {payment.MetodoPago}";
    public string? Reference => payment?.ReferenciaPasarela is { Length: > 0 } reference ? $"Referencia: {reference}" : null;
    public string? Status => payment is null ? null : PaymentOrigin.PaymentStatus(payment);
    public Color StatusColor => payment?.Estado == "RECHAZADO" ? Ui.Error : Ui.Teal;
    public string? Notice { get; private set; }
    public bool IsBusy { get; private set; }
    public string? Method { get; private set; }
    public bool ShowMethod => initialized && canPay && api.SignedIn && !unavailable && (payment is null || choosingNewAttempt);
    public bool CanChooseMethod => !IsBusy && creation is null;
    public bool CanCreate => ShowMethod && !IsBusy && (Method is not null || creation is not null);
    public string CreateText => creation is null ? "Iniciar pago" : "Reintentar el alta";
    public bool CanSimulate => initialized && canPay && api.SignedIn && !unavailable
        && payment is { Estado: "PENDIENTE", Simulado: true } && !IsBusy;
    public bool ShowResults => CanSimulate && simulation is null;
    public bool CanRetrySimulation => CanSimulate && simulation is not null;
    public bool ShowNewAttempt => initialized && canPay && api.SignedIn && !unavailable
        && payment?.Estado == "RECHAZADO" && !choosingNewAttempt;
    public bool ShowAutomaticRefresh => payment?.Estado == "PENDIENTE" && api.SignedIn;
    internal PaymentItem? PaymentForReceipt => !IsBusy && api.SignedIn
        && payment is { Simulado: true, Estado: "APROBADO" or "REEMBOLSADO" } ? payment : null;

    internal void SelectMethod(string? method)
    {
        if (!CanChooseMethod) return;
        Method = method;
        Notify();
    }

    internal void ChooseNewAttempt()
    {
        if (!ShowNewAttempt || IsBusy) return;
        choosingNewAttempt = true;
        Notice = null;
        Notify();
    }

    internal async Task ObserveAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(RefreshInterval);
        while (await timer.WaitForNextTickAsync(ct))
        {
            if (!ShowAutomaticRefresh || IsBusy || payment is not { } current) continue;
            int started = revision;
            try
            {
                var observed = await api.PaymentAsync(current.PagoId, ct);
                if (ct.IsCancellationRequested || started != revision || IsBusy) continue;
                if (observed.Estado != current.Estado || creation is null && simulation is null && !unavailable)
                    Notice = null;
                Apply(observed);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                if (started != revision || IsBusy) continue;
                Notice = api.SignedIn
                    ? "No se pudo actualizar el pago. Se volverá a consultar."
                    : ex.Message;
                Notify();
            }
        }
    }

    internal async Task RefreshAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        Start("Consultando el pago…");
        try
        {
            var found = origin.Find(await api.PaymentsAsync(ct));
            if (found is not null) found = await api.PaymentAsync(found.PagoId, ct);
            ct.ThrowIfCancellationRequested();
            Notice = creation is not null
                ? "Si el alta no se confirmó, vuelve a enviarla con la misma clave."
                : simulation is not null && found?.Estado == "PENDIENTE"
                    ? "El pago sigue pendiente. Puedes reintentar la misma simulación."
                    : null;
            Apply(found);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Notice = ex.Message;
        }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    internal async Task CreateAsync()
    {
        if (!CanCreate) return;
        Start("Iniciando pago…");
        try
        {
            if (creation is null)
            {
                var found = origin.Find(await api.PaymentsAsync());
                if (found is not null && found.Estado != "RECHAZADO")
                {
                    Notice = null;
                    Apply(found);
                    return;
                }
                creation = new PaymentRequest(origin.BookingId, origin.OrderId, Method!, Guid.NewGuid());
            }
            var request = creation;
            await SubmitAsync(() => api.CreatePaymentAsync(request), paymentId: null);
        }
        catch (Exception ex) { Notice = ex.Message; }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    internal async Task SimulateAsync(string? result)
    {
        if (!CanSimulate || payment is null || (simulation is null && result is null)) return;
        var id = payment.PagoId;
        var request = simulation ??= new PaymentEvent(Guid.NewGuid(), result!);
        Start("Enviando simulación…");
        try { await SubmitAsync(() => api.SimulatePaymentAsync(id, request), id); }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    private async Task SubmitAsync(Func<Task<PaymentItem>> send, int? paymentId)
    {
        bool uncertain = false;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                Complete(await send());
                return;
            }
            catch (Exception ex) when (ex is ApiError { Status: HttpStatusCode.Conflict } || CanRetry(ex))
            {
                bool conflict = ex is ApiError { Status: HttpStatusCode.Conflict };
                uncertain |= !conflict;
                Notice = "Consultando el estado del pago…";
                Notify();
                try
                {
                    if (paymentId is int id)
                    {
                        var observed = await api.PaymentAsync(id);
                        if (observed.Estado != "PENDIENTE")
                        {
                            Complete(observed);
                            return;
                        }
                    }
                    var found = origin.Find(await api.PaymentsAsync());
                    if (found?.Estado == "APROBADO" || (conflict && paymentId is null && found?.Estado == "PENDIENTE"))
                    {
                        Complete(found);
                        return;
                    }
                    if (conflict)
                    {
                        canPay = await origin.CanStillPayAsync(api);
                        if (!uncertain || !canPay) ClearRequests();
                        Notice = canPay ? ex.Message : "El pedido o la reserva ya no admite pagos.";
                        return;
                    }
                }
                catch (Exception lookup) when (lookup is ApiError or IOException or TimeoutException or InvalidDataException)
                {
                    if (!api.SignedIn)
                    {
                        Notice = lookup.Message;
                        return;
                    }
                }
                if (!conflict && attempt == 0 && api.SignedIn) continue;
                Notice = "El resultado todavía no se pudo confirmar. Consulta el estado o reintenta la misma operación.";
                return;
            }
            catch (Exception ex)
            {
                if (!uncertain) ClearRequests();
                unavailable = ex is ApiError { Status: HttpStatusCode.Forbidden };
                Notice = ex.Message;
                return;
            }
        }
    }

    private static bool CanRetry(Exception error) => error is IOException or TimeoutException or InvalidDataException
        || error is ApiError apiError && (int)apiError.Status >= 500;

    private void Start(string message)
    {
        revision++;
        IsBusy = true;
        Notice = message;
        Notify();
    }

    private void Complete(PaymentItem item)
    {
        ClearRequests();
        Notice = null;
        Apply(item);
    }

    private void ClearRequests()
    {
        creation = null;
        simulation = null;
    }

    private void Apply(PaymentItem? item)
    {
        if (item?.PagoId != payment?.PagoId || item?.Estado != payment?.Estado)
        {
            choosingNewAttempt = false;
            simulation = null;
            if (item?.Estado == "APROBADO")
            {
                creation = null;
                Notice = null;
            }
        }
        payment = item;
        initialized = true;
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, AllProperties);
}

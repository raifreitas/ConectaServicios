namespace ConectaServicios.Cliente;

internal sealed partial class ServicePage : ContentPage
{
    private readonly ApiClient api;
    private readonly ServiceItem service;
    private readonly Action onBooked;
    private CancellationTokenSource? activeRequest;
    private bool agendaOpened, booking, registering;

    public ServicePage(ApiClient api, ServiceItem service, Action onBooked)
    {
        this.api = api;
        this.service = service;
        this.onBooked = onBooked;
        InitializeComponent();
        category.Text = service.Categoria; serviceName.Text = service.Nombre; business.Text = service.Negocio;
        price.Text = $"{Ui.Price(service.Precio)} · {service.DuracionMinutos} min";
        reload.Clicked += async (_, _) => await ReloadAsync();
        register.Clicked += async (_, _) => await RegisterAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        UpdateAccountAction();
        if (agendaOpened) return;
        agendaOpened = true;
        await ReloadAsync();
    }

    protected override void OnDisappearing()
    {
        if (!registering && !booking) activeRequest?.Cancel();
        base.OnDisappearing();
    }

    private void UpdateAccountAction()
    {
        register.IsVisible = !api.SignedIn;
        register.IsEnabled = !registering && !booking;
    }

    private async Task RegisterAsync()
    {
        if (registering || booking || api.SignedIn) return;
        registering = true;
        UpdateAccountAction();
        try { await AccountPage.ShowAsync(Navigation, api, startInRegistrationMode: true); }
        finally
        {
            registering = false;
            UpdateAccountAction();
        }
    }

    private async Task ReloadAsync(string? notice = null)
    {
        activeRequest?.Cancel();
        using var current = new CancellationTokenSource();
        activeRequest = current;
        list.ItemsSource = null;
        Ui.Announce(status, "Consultando la agenda…");
        try
        {
            var slots = await api.SlotsAsync(service.ServicioId, current.Token);
            current.Token.ThrowIfCancellationRequested();
            list.ItemsSource = slots.OrderBy(slot => slot.InicioUtc).Select(SlotView).ToArray();
            var empty = slots.Length == 0 ? "No hay turnos publicados para este servicio." : null;
            Ui.Announce(status, string.Join(" ", new[] { notice, empty }.Where(value => value != null)));
        }
        catch (Exception) when (current.IsCancellationRequested) { }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { if (ReferenceEquals(activeRequest, current)) activeRequest = null; }
    }

    private CardData SlotView(Slot slot) => new(
        $"{Ui.Hour(slot.InicioUtc)} – {Ui.Hour(slot.FinUtc)}", $"{slot.Profesional} · {slot.Sede}\n{slot.Direccion}",
        Ui.Day(slot.InicioUtc), slot.Estado,
        slot.Estado == "LIBRE" ? [new CardAction("Solicitar", () => BookAsync(slot), $"Reservar con {slot.Profesional}")] : []);

    private async Task BookAsync(Slot slot)
    {
        if (booking || registering || slot.Estado != "LIBRE") return;
        booking = true;
        UpdateAccountAction();
        list.IsEnabled = reload.IsEnabled = false;
        try
        {
            if (!api.SignedIn && !await AccountPage.ShowAsync(Navigation, api)) return;
            string summary = $"{service.Nombre} · {Ui.Price(service.Precio)}\n{Ui.Day(slot.InicioUtc)}, {Ui.Hour(slot.InicioUtc)} (hora de Perú)\n{slot.Profesional} · {slot.Sede}\n{slot.Direccion}";
            if (!await DisplayAlertAsync("Solicitar reserva", summary + "\nEl prestador debe aceptar tu solicitud.", "Solicitar", "Volver")) return;
            Ui.Announce(status, "Registrando tu reserva…");
            var result = await api.BookAsync(service.ServicioId, slot.TurnoId);
            await DisplayAlertAsync($"Reserva #{result.ReservaId}",
                $"{result.Servicio}\nEstado: {result.Estado}\n{Ui.BookingProgress(result.Estado)}\nPrecio acordado: {Ui.Price(result.PrecioAcordado)}",
                "Ver mis reservas");
            onBooked();
            await Navigation.PopAsync();
        }
        catch (ApiError ex) when (ex.Status == System.Net.HttpStatusCode.Conflict)
        {
            await ReloadAsync("El turno cambió y ya no se puede reservar. Elige otro horario.");
        }
        catch (Exception ex)
        {
            var detail = ex is IOException or TimeoutException ? ex.Message + " Consulta Mis reservas antes de volver a reservar." : ex.Message;
            Ui.Announce(status, detail, true);
        }
        finally
        {
            booking = false;
            list.IsEnabled = reload.IsEnabled = true;
            UpdateAccountAction();
        }
    }
}

namespace ConectaServicios.Cliente;

internal sealed partial class ServicePage : ContentPage
{
    private readonly ApiClient api;
    private readonly ServiceItem service;
    private readonly Func<Booking, Task> onBooked;
    private readonly Func<Task> openSearch;
    private CancellationTokenSource? activeRequest;
    private bool agendaOpened, booking, registering;

    public ServicePage(ApiClient api, ServiceItem service, Func<Booking, Task> onBooked, Func<Task> openSearch)
    {
        this.api = api;
        this.service = service;
        this.onBooked = onBooked;
        this.openSearch = openSearch;
        InitializeComponent();
        servicePhoto.Source = api.ApiImage("servicios", service.ServicioId);
        category.Text = Ui.DisplayText(service.Categoria);
        serviceName.Text = Ui.DisplayText(service.Nombre);
        business.Text = Ui.DisplayText(service.Negocio);
        price.Text = Ui.Price(service.Precio);
        duration.Text = $"Duración: {service.DuracionMinutos} min";
        locationMode.Text = service.AdmiteDomicilio ? "Atención en sede o a domicilio" : "Atención en sede";
        description.Text = string.IsNullOrWhiteSpace(service.Descripcion)
            ? "El prestador aún no añadió una descripción." : Ui.DisplayText(service.Descripcion);
        reload.Clicked += async (_, _) => await ReloadAsync();
        register.Clicked += async (_, _) => await RegisterAsync();
    }

    private void DetailScrolled(object sender, ScrolledEventArgs e)
    {
        var progress = (float)Math.Clamp(e.ScrollY / 180, 0, 1);
        compactHeader.BackgroundColor = Ui.Header.WithAlpha(progress);
        foreach (var button in new[] { backButton, searchButton })
        {
            button.BackgroundColor = Ui.Surface.WithAlpha(1 - progress);
            button.TextColor = Ui.Ink;
        }
    }

    private async void BackClicked(object sender, EventArgs e) => await Navigation.PopAsync();
    private async void SearchClicked(object sender, EventArgs e) => await openSearch();
    private async void SlotsClicked(object sender, EventArgs e) =>
        await detailScroll.ScrollToAsync(slotsSection, ScrollToPosition.Start, true);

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
        slotsList.Children.Clear();
        Ui.Announce(status, "Consultando la agenda…");
        try
        {
            var slots = await api.SlotsAsync(service.ServicioId, current.Token);
            current.Token.ThrowIfCancellationRequested();
            foreach (var slot in slots.OrderBy(slot => slot.InicioUtc))
                slotsList.Children.Add(new RecordCard { BindingContext = SlotView(slot) });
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
        slotsList.IsEnabled = reload.IsEnabled = false;
        try
        {
            if (!api.SignedIn && !await AccountPage.ShowAsync(Navigation, api)) return;
            string summary = $"{service.Nombre} · {Ui.Price(service.Precio)}\n{Ui.Day(slot.InicioUtc)}, {Ui.Hour(slot.InicioUtc)} (hora de Perú)\n{slot.Profesional} · {slot.Sede}\n{slot.Direccion}";
            if (!await DisplayAlertAsync("Solicitar reserva", summary + "\nEl prestador debe aceptar tu solicitud.", "Solicitar", "Volver")) return;
            Ui.Announce(status, "Registrando tu reserva…");
            var result = await api.BookAsync(service.ServicioId, slot.TurnoId);
            await onBooked(result);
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
            slotsList.IsEnabled = reload.IsEnabled = true;
            UpdateAccountAction();
        }
    }
}

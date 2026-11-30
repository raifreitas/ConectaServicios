namespace ConectaServicios.Cliente;

internal sealed class ServicePage : ContentPage
{
    private readonly ApiClient api;
    private readonly ServiceItem service;
    private readonly Action onBooked;
    private readonly Label status = Ui.Status();
    private readonly CollectionView list = new() { SelectionMode = SelectionMode.None };
    private readonly Button reload = Ui.Action("Actualizar", false);
    private readonly Button register = Ui.Action("Crear cuenta", false);
    private CancellationTokenSource? activeRequest;
    private bool agendaOpened, booking, registering;

    public ServicePage(ApiClient api, ServiceItem service, Action onBooked)
    {
        this.api = api;
        this.service = service;
        this.onBooked = onBooked;
        Title = "Horarios";
        BackgroundColor = Ui.Paper;
        var heading = new VerticalStackLayout { Spacing = 5, Children =
        {
            Ui.Text(service.Categoria, 14, Ui.Teal, true), Ui.Text(service.Nombre, 30, bold: true),
            Ui.Text(service.Negocio, 17, Ui.Muted),
            Ui.Text($"{Ui.Price(service.Precio)}  ·  {service.DuracionMinutos} min", 18, bold: true)
        } };
        var subtitle = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        subtitle.Add(Ui.Text("Agenda del servicio", 21, bold: true));
        subtitle.Add(new HorizontalStackLayout { Spacing = 8, Children = { register, reload } }, 1);
        var top = new VerticalStackLayout { Spacing = 11, Children = { heading, subtitle, Ui.Text("Hora de Perú", 14, Ui.Muted), status } };
        var body = new Grid { Padding = new Thickness(22, 15, 22, 8), RowSpacing = 12,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        body.Add(top); body.Add(list, 0, 1);
        Content = body;
        list.ItemTemplate = new DataTemplate(() => new RecordRow<Slot>(SlotView));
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
            list.ItemsSource = slots.OrderBy(slot => slot.InicioUtc).ToArray();
            var empty = slots.Length == 0 ? "No hay turnos publicados para este servicio." : null;
            Ui.Announce(status, string.Join(" ", new[] { notice, empty }.Where(value => value != null)));
        }
        catch (Exception) when (current.IsCancellationRequested) { }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { if (ReferenceEquals(activeRequest, current)) activeRequest = null; }
    }

    private View SlotView(Slot slot)
    {
        var libre = slot.Estado == "LIBRE";
        var button = Ui.Action(libre ? "Solicitar" : slot.Estado);
        button.IsEnabled = libre;
        SemanticProperties.SetDescription(button, $"Reservar el {Ui.Day(slot.InicioUtc)} a las {Ui.Hour(slot.InicioUtc)} con {slot.Profesional}");
        button.Clicked += async (_, _) => await BookAsync(slot);
        var info = new VerticalStackLayout { Spacing = 3, Children =
        {
            Ui.Text(Ui.Day(slot.InicioUtc), 15, Ui.Teal, true),
            Ui.Text($"{Ui.Hour(slot.InicioUtc)} – {Ui.Hour(slot.FinUtc)}", 23, bold: true),
            Ui.Text(slot.Profesional, 16), Ui.Text($"{slot.Sede}  ·  {slot.Direccion}", 14, Ui.Muted)
        } };
        var card = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        card.Add(info); card.Add(button, 1);
        return Ui.Card(card);
    }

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

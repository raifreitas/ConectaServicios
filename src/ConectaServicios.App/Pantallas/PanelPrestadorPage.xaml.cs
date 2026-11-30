namespace ConectaServicios.Cliente;

internal sealed partial class PanelPrestadorPage : ContentPage
{
    private readonly ApiClient api;
    private readonly PanelPrestadorViewModel viewModel;
    private CancellationTokenSource? visible;
    private bool rendering;
    private bool openingReceipt;

    internal PanelPrestadorPage(ApiClient api)
    {
        this.api = api;
        viewModel = new PanelPrestadorViewModel(api);
        InitializeComponent();
        refresh.Clicked += async (_, _) => await WhileVisibleAsync(viewModel.RefreshAsync);
        bookings.Clicked += async (_, _) => await WhileVisibleAsync(ct => viewModel.SelectAsync(PanelSection.Bookings, ct));
        orders.Clicked += async (_, _) => await WhileVisibleAsync(ct => viewModel.SelectAsync(PanelSection.Orders, ct));
        receipts.Clicked += async (_, _) => await WhileVisibleAsync(ct => viewModel.SelectAsync(PanelSection.Receipts, ct));
        businesses.SelectedIndexChanged += async (_, _) =>
        {
            if (!rendering && businesses.SelectedItem is PanelBusiness selected)
                await WhileVisibleAsync(ct => viewModel.SelectAsync(selected, ct));
        };
        viewModel.PropertyChanged += (_, _) => Render();
        Render();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        visible = new CancellationTokenSource();
        await WhileVisibleAsync(viewModel.RefreshAsync);
    }

    protected override void OnDisappearing()
    {
        visible?.Cancel();
        visible?.Dispose();
        visible = null;
        base.OnDisappearing();
    }

    private async Task WhileVisibleAsync(Func<CancellationToken, Task> action)
    {
        if (visible is not { } current) return;
        CancellationToken ct = current.Token;
        Ui.Announce(navigationError, null);
        try { await action(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    internal void RefreshTheme() => Render();
    private void Render()
    {
        rendering = true;
        var selected = viewModel.Selected;
        if (!ReferenceEquals(businesses.ItemsSource, viewModel.Businesses)) businesses.ItemsSource = viewModel.Businesses;
        businesses.SelectedItem = selected;
        var ready = !viewModel.IsBusy;
        businesses.IsEnabled = list.IsEnabled = refresh.IsEnabled = ready;
        SetTab(bookings, PanelSection.Bookings);
        SetTab(orders, PanelSection.Orders);
        SetTab(receipts, PanelSection.Receipts);
        list.ItemsSource = viewModel.Items.Select(RenderItem).ToArray();
        Ui.Announce(status, viewModel.Notice);
        rendering = false;

        void SetTab(Button button, PanelSection section)
        {
            button.IsVisible = selected?.CanOpen(section) == true;
            button.IsEnabled = ready;
            button.BackgroundColor = viewModel.Section == section ? Ui.Teal : Ui.Surface;
            button.TextColor = viewModel.Section == section ? Ui.OnPrimary : Ui.Teal;
        }
    }

    private CardData RenderItem(object item) => item switch
    {
        Booking b => new(b.Servicio, $"{Ui.Day(b.InicioUtc)} · {Ui.Hour(b.InicioUtc)}\n{b.Profesional} · {b.Sede}", $"Reserva #{b.ReservaId} · {b.Estado}", "",
            b.Estado == "PENDIENTE" && viewModel.Selected?.CanManageBookings == true
            ? [new CardAction("Confirmar", () => WhileVisibleAsync(ct => viewModel.ConfirmAsync(b, ct)))] : []),
        OrderItem o => new($"Pedido #{o.ReservaProductoId} · {o.Estado}", $"{Ui.Day(o.FechaReservaUtc)} · {Ui.Price(o.Total)}"),
        PanelPayment p => new($"{p.Origin} · Pago #{p.Payment.PagoId}", $"Aprobado · {Ui.Price(p.Payment.Monto)}", "", "",
            new CardAction("Abrir comprobante", () => WhileVisibleAsync(ct => OpenReceiptAsync(p, ct)))),
        _ => new("Registro no disponible")
    };

    private async Task OpenReceiptAsync(PanelPayment entry, CancellationToken ct)
    {
        if (openingReceipt || viewModel.IsBusy || viewModel.Selected is not { IsOwner: true } selected) return;
        openingReceipt = true;
        try
        {
            var receipt = await api.ReceiptAsync(entry.Payment.PagoId, ct);
            ct.ThrowIfCancellationRequested();
            if (viewModel.Selected?.Id != selected.Id || viewModel.Section != PanelSection.Receipts) return;
            Page target = receipt is not null
                ? new ComprobantePage(api, entry.Payment, entry.Origin, receipt)
                : new EmitirComprobantePage(api, entry);
            await Navigation.PushAsync(target);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Ui.Announce(navigationError, ex.Message, true); }
        finally { openingReceipt = false; }
    }
}

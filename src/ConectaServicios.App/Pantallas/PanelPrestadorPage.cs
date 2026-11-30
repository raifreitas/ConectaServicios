namespace ConectaServicios.Cliente;

internal sealed class PanelPrestadorPage : ContentPage
{
    private readonly ApiClient api;
    private readonly PanelPrestadorViewModel viewModel;
    private readonly Picker businesses = new() { Title = "Negocio", ItemDisplayBinding = new Binding(nameof(PanelBusiness.Display)) };
    private readonly Button bookings = Ui.Action("Reservas", false);
    private readonly Button orders = Ui.Action("Pedidos", false);
    private readonly Button receipts = Ui.Action("Comprobantes", false);
    private readonly Button refresh = Ui.Action("Actualizar", false);
    private readonly Label status = Ui.Status();
    private readonly Label navigationError = Ui.Status();
    private readonly CollectionView list = new() { SelectionMode = SelectionMode.None };
    private CancellationTokenSource? visible;
    private bool rendering;
    private bool openingReceipt;

    internal PanelPrestadorPage(ApiClient api)
    {
        this.api = api;
        viewModel = new PanelPrestadorViewModel(api);
        Title = "Panel del prestador";
        BackgroundColor = Ui.Paper;

        var tabs = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var button in new[] { bookings, orders, receipts })
        {
            button.Margin = new Thickness(0, 0, 8, 4);
            tabs.Children.Add(button);
        }
        var layout = new Grid
        {
            Padding = new Thickness(17, 12), RowSpacing = 6,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }
        };
        layout.Add(new VerticalStackLayout
        {
            Spacing = 7,
            Children = { Ui.Labeled("Negocio", businesses), tabs, refresh, status, navigationError }
        });
        layout.Add(list, 0, 1);
        list.ItemTemplate = new DataTemplate(() => new RecordRow<object>(RenderItem));
        Content = layout;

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
        list.ItemsSource = viewModel.Items;
        Ui.Announce(status, viewModel.Notice);
        rendering = false;

        void SetTab(Button button, PanelSection section)
        {
            button.IsVisible = selected?.CanOpen(section) == true;
            button.IsEnabled = ready;
            button.BackgroundColor = viewModel.Section == section ? Ui.Teal : Colors.White;
            button.TextColor = viewModel.Section == section ? Colors.White : Ui.Teal;
        }
    }

    private View RenderItem(object item)
    {
        var content = new VerticalStackLayout { Spacing = 5 };
        switch (item)
        {
            case Booking booking:
                content.Children.Add(Ui.Text($"Reserva #{booking.ReservaId} · {booking.Estado}", 17, Ui.Teal, true));
                content.Children.Add(Ui.Text(booking.Servicio, 20, bold: true));
                content.Children.Add(Ui.Text($"{Ui.Day(booking.InicioUtc)} · {Ui.Hour(booking.InicioUtc)}", 15));
                content.Children.Add(Ui.Text($"{booking.Profesional} · {booking.Sede}", 15, Ui.Muted));
                if (booking.Estado == "PENDIENTE" && viewModel.Selected?.CanManageBookings == true)
                {
                    var confirm = Ui.Action("Confirmar");
                    SemanticProperties.SetDescription(confirm, $"Confirmar reserva #{booking.ReservaId}");
                    confirm.Clicked += async (_, _) => await WhileVisibleAsync(ct => viewModel.ConfirmAsync(booking, ct));
                    content.Children.Add(confirm);
                }
                break;
            case OrderItem order:
                content.Children.Add(Ui.Text($"Pedido #{order.ReservaProductoId} · {order.Estado}", 19, bold: true));
                content.Children.Add(Ui.Text($"{Ui.Day(order.FechaReservaUtc)} · {Ui.Price(order.Total)}"));
                break;
            case PanelPayment entry:
                content.Children.Add(Ui.Text($"{entry.Origin} · Pago #{entry.Payment.PagoId}", 19, bold: true));
                content.Children.Add(Ui.Text($"Aprobado · {Ui.Price(entry.Payment.Monto)}"));
                var open = Ui.Action("Abrir comprobante");
                SemanticProperties.SetDescription(open, $"Abrir comprobante del pago #{entry.Payment.PagoId}");
                open.Clicked += async (_, _) => await WhileVisibleAsync(ct => OpenReceiptAsync(entry, ct));
                content.Children.Add(open);
                break;
        }
        return Ui.Card(content);
    }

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

namespace ConectaServicios.Cliente;

internal sealed class PagoPage : ContentPage
{
    private static readonly string[] MethodLabels = ["Yape", "Plin", "Tarjeta", "Transferencia"];
    private static readonly string[] MethodCodes = ["YAPE", "PLIN", "TARJETA", "TRANSFERENCIA"];

    private readonly PagoViewModel viewModel;
    private readonly Label amount = Ui.Text("", 27, bold: true);
    private readonly Label detail = Ui.Text("", 15, Ui.Muted);
    private readonly Label reference = Ui.Text("", 14, Ui.Muted);
    private readonly Label state = Ui.Text("", 22, bold: true);
    private readonly Label notice = Ui.Text("", 15, Ui.Muted);
    private readonly Label autoRefresh = Ui.Text("El estado se actualiza automáticamente.", 14, Ui.Muted);
    private readonly Picker method = new() { Title = "Elige un método simulado", ItemsSource = MethodLabels };
    private readonly Button create = Ui.Action("Iniciar pago");
    private readonly Button approve = Ui.Action("Simular aprobación");
    private readonly Button reject = Ui.Action("Simular rechazo", false);
    private readonly Button retry = Ui.Action("Reintentar simulación");
    private readonly Button newAttempt = Ui.Action("Nuevo intento");
    private readonly Button receipt = Ui.Action("Ver comprobante");
    private readonly Button refresh = Ui.Action("Consultar estado", false);
    private readonly Button back;
    private readonly View methodField;
    private CancellationTokenSource? lifetime;
    private bool openingReceipt;

    internal PagoPage(ApiClient api, PaymentOrigin origin)
    {
        viewModel = new PagoViewModel(api, origin);
        Title = "Pago simulado";
        BackgroundColor = Ui.Paper;
        NavigationPage.SetHasBackButton(this, false);

        var simulationBanner = new VerticalStackLayout
        {
            Padding = new Thickness(22, 12),
            BackgroundColor = Ui.Teal,
            Children =
            {
                Ui.Text("SIMULACIÓN LOCAL", 17, Colors.White, true),
                Ui.Text("Sin dinero real", 15, Colors.White)
            }
        };
        methodField = Ui.Labeled("Método de pago", method);
        back = Ui.Action(origin.ReturnText, false);
        var body = new VerticalStackLayout
        {
            Padding = new Thickness(22, 16), Spacing = 11, MaximumWidthRequest = 600,
            Children =
            {
                Ui.Card(new VerticalStackLayout
                {
                    Spacing = 5,
                    Children = { Ui.Text(origin.Title, 20, bold: true), amount, detail, reference }
                }),
                state, autoRefresh, notice, methodField, create, approve, reject, retry, newAttempt, receipt, refresh, back
            }
        };
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(simulationBanner);
        layout.Add(new ScrollView { Content = body }, 0, 1);
        Content = layout;

        method.SelectedIndexChanged += (_, _) =>
            viewModel.SelectMethod(method.SelectedIndex < 0 ? null : MethodCodes[method.SelectedIndex]);
        create.Clicked += async (_, _) => await viewModel.CreateAsync();
        approve.Clicked += async (_, _) => await viewModel.SimulateAsync("APROBADO");
        reject.Clicked += async (_, _) => await viewModel.SimulateAsync("RECHAZADO");
        retry.Clicked += async (_, _) => await viewModel.SimulateAsync(null);
        newAttempt.Clicked += (_, _) => viewModel.ChooseNewAttempt();
        receipt.Clicked += async (_, _) =>
        {
            if (openingReceipt || viewModel.PaymentForReceipt is not { } payment) return;
            openingReceipt = true;
            try { await Navigation.PushAsync(new ComprobantePage(api, payment, origin.Title)); }
            finally { openingReceipt = false; }
        };
        refresh.Clicked += async (_, _) =>
        {
            if (lifetime is { } current) await RefreshAsync(current.Token);
        };
        back.Clicked += async (_, _) =>
        {
            if (!viewModel.IsBusy) await Navigation.PopAsync();
        };
        viewModel.PropertyChanged += (_, _) => Render();
        Render();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        lifetime?.Cancel();
        using var current = new CancellationTokenSource();
        lifetime = current;
        try
        {
            await RefreshAsync(current.Token);
            await viewModel.ObserveAsync(current.Token);
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested) { }
        finally { if (ReferenceEquals(lifetime, current)) lifetime = null; }
    }

    protected override void OnDisappearing()
    {
        lifetime?.Cancel();
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed() => viewModel.IsBusy || base.OnBackButtonPressed();

    private async Task RefreshAsync(CancellationToken ct)
    {
        try { await viewModel.RefreshAsync(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private void Render()
    {
        amount.Text = viewModel.Amount;
        detail.Text = viewModel.Detail;
        detail.IsVisible = detail.Text is not null;
        reference.Text = viewModel.Reference;
        reference.IsVisible = reference.Text is not null;
        if (state.Text != viewModel.Status) Ui.Announce(state, viewModel.Status);
        state.TextColor = viewModel.StatusColor;
        if (notice.Text != viewModel.Notice) Ui.Announce(notice, viewModel.Notice);
        autoRefresh.IsVisible = viewModel.ShowAutomaticRefresh;
        methodField.IsVisible = create.IsVisible = viewModel.ShowMethod;
        method.IsEnabled = viewModel.CanChooseMethod;
        create.Text = viewModel.CreateText;
        create.IsEnabled = viewModel.CanCreate;
        approve.IsVisible = reject.IsVisible = viewModel.ShowResults;
        retry.IsVisible = viewModel.CanRetrySimulation;
        newAttempt.IsVisible = viewModel.ShowNewAttempt;
        receipt.IsVisible = viewModel.PaymentForReceipt is not null;
        newAttempt.IsEnabled = refresh.IsEnabled = back.IsEnabled = !viewModel.IsBusy;
    }
}

namespace ConectaServicios.Cliente;

internal sealed partial class PagoPage : ContentPage
{
    private static readonly string[] MethodLabels = ["Yape", "Plin", "Tarjeta", "Transferencia"];
    private static readonly string[] MethodCodes = ["YAPE", "PLIN", "TARJETA", "TRANSFERENCIA"];

    private readonly PagoViewModel viewModel;
    private CancellationTokenSource? lifetime;
    private bool openingReceipt;

    internal PagoPage(ApiClient api, PaymentOrigin origin)
    {
        viewModel = new PagoViewModel(api, origin);
        InitializeComponent();
        originTitle.Text = origin.Title; back.Text = origin.ReturnText; method.ItemsSource = MethodLabels;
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

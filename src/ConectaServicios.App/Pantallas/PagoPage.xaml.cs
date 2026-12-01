namespace ConectaServicios.Cliente;

internal sealed partial class PagoPage : ContentPage
{
    private readonly PagoViewModel viewModel;
    private CancellationTokenSource? lifetime;
    private bool openingReceipt;

    internal PagoPage(ApiClient api, PaymentOrigin origin, Func<Task>? returnToActivity = null)
    {
        viewModel = new PagoViewModel(api, origin);
        InitializeComponent();
        originTitle.Text = origin.Title; back.Text = origin.ReturnText;
        card.TextChanged += (_, _) => UpdateCardButton();
        create.Clicked += async (_, _) => await viewModel.CreateAsync();
        submitCard.Clicked += async (_, _) =>
        {
            card.Unfocus();
            await viewModel.SimulateAsync(card.Text);
        };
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
            if (viewModel.IsBusy) return;
            if (returnToActivity is null) await Navigation.PopAsync();
            else await returnToActivity();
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
        create.IsVisible = viewModel.ShowCreate;
        create.Text = viewModel.CreateText;
        create.IsEnabled = viewModel.CanCreate;
        cardField.IsVisible = viewModel.ShowCard;
        card.IsEnabled = viewModel.CanEnterCard;
        if (!viewModel.ShowCard) card.Text = null;
        submitCard.IsVisible = viewModel.ShowSubmitCard;
        UpdateCardButton();
        retry.IsVisible = viewModel.ShowRetrySimulation;
        retry.IsEnabled = !viewModel.IsBusy;
        newAttempt.IsVisible = viewModel.ShowNewAttempt;
        receipt.IsVisible = viewModel.PaymentForReceipt is not null;
        newAttempt.IsEnabled = refresh.IsEnabled = back.IsEnabled = !viewModel.IsBusy;
    }

    private void UpdateCardButton() => submitCard.IsEnabled = viewModel.CanEnterCard && !string.IsNullOrWhiteSpace(card.Text);
}

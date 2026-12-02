namespace ConectaServicios.Cliente;

internal sealed partial class ConfirmarPedidoPage : ContentPage
{
    private readonly ApiClient api;
    private readonly int businessId;
    private readonly ConfirmarPedidoViewModel viewModel;
    private readonly TaskCompletionSource<OrderItem?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int destinationRequest;
    private bool closing;

    private ConfirmarPedidoPage(ApiClient api, ProductItem product, string availability, int initialQuantity)
    {
        this.api = api;
        businessId = product.NegocioId;
        viewModel = new ConfirmarPedidoViewModel(api, product, initialQuantity);
        BindingContext = viewModel;
        InitializeComponent();
        productName.Text = product.Nombre; unitPrice.Text = $"Precio unitario {Ui.Price(product.Precio)}"; availabilityText.Text = availability;
        less.Clicked += (_, _) => viewModel.Decrease(); more.Clicked += (_, _) => viewModel.Increase();
        delivery.SelectedIndexChanged += async (_, _) => await LoadDestinationsAsync();
        destination.SelectedIndexChanged += (_, _) =>
            viewModel.SetDestination(delivery.SelectedIndex == 1, (destination.SelectedItem as CartDestination)?.Id);
        newAddress.Clicked += async (_, _) => await new GestionApp(api, Navigation).OpenAddressesAsync();
        back.Clicked += async (_, _) => { if (viewModel.CanGoBack) await CloseAsync(null); };
        confirm.Clicked += async (_, _) => await ConfirmAsync();
    }

    internal static async Task<OrderItem?> ShowAsync(INavigation navigation, ApiClient api, ProductItem product, string availability, int initialQuantity = 1)
    {
        var page = new ConfirmarPedidoPage(api, product, availability, initialQuantity);
        await navigation.PushModalAsync(new NavigationPage(page));
        return await page.completion.Task;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (delivery.SelectedIndex == 1 && viewModel.CanEditDelivery)
            await LoadDestinationsAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        if (viewModel.CanGoBack) back.SendClicked();
        return true;
    }

    private async Task LoadDestinationsAsync()
    {
        int request = ++destinationRequest;
        bool homeDelivery = delivery.SelectedIndex == 1;
        var previous = (destination.SelectedItem as CartDestination)?.Id;
        destination.ItemsSource = null;
        viewModel.SetDestination(homeDelivery, null);
        newAddress.IsVisible = homeDelivery;
        if (delivery.SelectedIndex < 0) return;

        Ui.Announce(destinationStatus, "Cargando destinos…");
        try
        {
            var choices = await api.CheckoutDestinationsAsync(businessId, homeDelivery);
            if (request != destinationRequest || closing) return;
            destination.ItemsSource = choices;
            if (choices.Length > 0)
            {
                destination.SelectedItem = choices.FirstOrDefault(x => x.Id == previous) ?? choices[0];
                Ui.Announce(destinationStatus, null);
            }
            else
            {
                Ui.Announce(destinationStatus, homeDelivery
                    ? "Agrega una dirección propia para continuar."
                    : "No hay sedes disponibles para recojo.");
            }
        }
        catch (Exception ex)
        {
            if (request == destinationRequest && !closing) Ui.Announce(destinationStatus, ex.Message, true);
        }
    }

    private async Task ConfirmAsync()
    {
        var order = await viewModel.ConfirmAsync();
        if (order is not null) await CloseAsync(order);
    }

    private async Task CloseAsync(OrderItem? order)
    {
        if (closing) return;
        closing = true;
        ++destinationRequest;
        try
        {
            await Navigation.PopModalAsync();
            completion.TrySetResult(order);
        }
        finally { closing = false; }
    }
}

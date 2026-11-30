namespace ConectaServicios.Cliente;

internal sealed partial class ConfirmarPedidoPage : ContentPage
{
    private readonly ConfirmarPedidoViewModel viewModel;
    private readonly Action onOrdered;

    internal ConfirmarPedidoPage(ApiClient api, ProductItem product, string availability, Action onOrdered)
    {
        this.onOrdered = onOrdered;
        viewModel = new ConfirmarPedidoViewModel(api, product);
        BindingContext = viewModel;
        InitializeComponent();
        productName.Text = product.Nombre; unitPrice.Text = $"Precio unitario {Ui.Price(product.Precio)}"; availabilityText.Text = availability;
        less.Clicked += (_, _) => viewModel.Decrease(); more.Clicked += (_, _) => viewModel.Increase();
        back.Clicked += async (_, _) => { if (viewModel.CanGoBack) await Navigation.PopAsync(); };
        confirm.Clicked += async (_, _) => await ConfirmAsync();
    }

    protected override bool OnBackButtonPressed() =>
        !viewModel.CanGoBack || base.OnBackButtonPressed();

    private async Task ConfirmAsync()
    {
        var order = await viewModel.ConfirmAsync();
        if (order is null) return;

        await DisplayAlertAsync($"Pedido #{order.ReservaProductoId}",
            $"Estado: {order.Estado}\n{Ui.OrderProgress(order.Estado)}\nTotal: {Ui.Price(order.Total)}", "Ver mis pedidos");
        onOrdered();
        await Navigation.PopAsync();
    }
}

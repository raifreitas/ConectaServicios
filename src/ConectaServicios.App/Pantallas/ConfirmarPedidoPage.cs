namespace ConectaServicios.Cliente;

internal sealed class ConfirmarPedidoPage : ContentPage
{
    private readonly ConfirmarPedidoViewModel viewModel;
    private readonly Action onOrdered;

    internal ConfirmarPedidoPage(ApiClient api, ProductItem product, string availability, Action onOrdered)
    {
        this.onOrdered = onOrdered;
        viewModel = new ConfirmarPedidoViewModel(api, product);
        BindingContext = viewModel;
        Title = "Confirmar pedido";
        BackgroundColor = Ui.Paper;
        NavigationPage.SetHasBackButton(this, false);

        var less = Ui.Action("−", false);
        SemanticProperties.SetDescription(less, "Reducir cantidad");
        less.SetBinding(Button.IsEnabledProperty, nameof(ConfirmarPedidoViewModel.CanDecrease));
        less.Clicked += (_, _) => viewModel.Decrease();
        var quantity = Ui.Text("", 20, bold: true);
        quantity.SetBinding(Label.TextProperty, nameof(ConfirmarPedidoViewModel.Quantity));
        var more = Ui.Action("+", false);
        SemanticProperties.SetDescription(more, "Aumentar cantidad");
        more.SetBinding(Button.IsEnabledProperty, nameof(ConfirmarPedidoViewModel.CanIncrease));
        more.Clicked += (_, _) => viewModel.Increase();
        var total = Ui.Text("", 23, bold: true);
        total.SetBinding(Label.TextProperty, nameof(ConfirmarPedidoViewModel.EstimatedTotalText));
        var status = Ui.Status();
        status.SetBinding(Label.TextProperty, nameof(ConfirmarPedidoViewModel.Status));
        status.SetBinding(Label.TextColorProperty, nameof(ConfirmarPedidoViewModel.StatusColor));
        status.SetBinding(Label.IsVisibleProperty, nameof(ConfirmarPedidoViewModel.HasStatus));
        var back = Ui.Action("Volver", false);
        back.SetBinding(Button.IsEnabledProperty, nameof(ConfirmarPedidoViewModel.CanGoBack));
        back.Clicked += async (_, _) => { if (viewModel.CanGoBack) await Navigation.PopAsync(); };
        var confirm = Ui.Action("Confirmar pedido");
        confirm.SetBinding(Button.TextProperty, nameof(ConfirmarPedidoViewModel.ConfirmText));
        confirm.SetBinding(Button.IsEnabledProperty, nameof(ConfirmarPedidoViewModel.CanConfirm));
        confirm.Clicked += async (_, _) => await ConfirmAsync();

        Content = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = new Thickness(24, 22), Spacing = 18, MaximumWidthRequest = 680,
            Children =
            {
                Ui.Card(new VerticalStackLayout { Spacing = 6, Children = {
                    Ui.Text(product.Nombre, 26, bold: true),
                    Ui.Text($"Precio unitario  {Ui.Price(product.Precio)}"),
                    Ui.Text(availability, 15, Ui.Teal)
                } }),
                Ui.Text("Cantidad", 16, bold: true),
                new HorizontalStackLayout { Spacing = 14, Children = { less, quantity, more } },
                Ui.Text("Total estimado", 16, Ui.Muted), total, status,
                new HorizontalStackLayout { Spacing = 10, Children = { back, confirm } }
            }
        } };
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

namespace ConectaServicios.Cliente;

internal sealed record RelatedProduct(string Nombre, string PriceText, Command Open);

internal sealed partial class ProductDetailPage : ContentPage
{
    private readonly ApiClient api;
    private readonly ProductItem product;
    private readonly ShoppingCart cart;
    private readonly Func<Task> showOrders;
    private bool buying;
    private string sellerName = "Negocio";
    internal ProductDetailPage(ApiClient api, ProductItem product, ShoppingCart cart, Func<Task> showOrders)
    {
        InitializeComponent(); this.api = api; this.product = product; this.cart=cart; this.showOrders = showOrders;
        name.Text = product.Nombre; price.Text = Ui.Price(product.Precio);
        productPhoto.Source = api.ApiImage("productos", product.ProductoId);
        availability.Text = product.ControlaStock ? product.StockDisponible switch
        { > 1 => $"{product.StockDisponible} unidades disponibles", 1 => "1 unidad disponible", _ => "Agotado" } : "Disponible";
        availability.TextColor = product.MaximumOrderQuantity > 0 ? Ui.Success : Ui.Muted;
        description.Text = string.IsNullOrWhiteSpace(product.Descripcion) ? "El vendedor aún no añadió una descripción." : product.Descripcion;
        buy.IsEnabled = order.IsEnabled = product.MaximumOrderQuantity > 0;
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var businesses = await api.ReadAsync($"api/catalogo/mapa?tipo=productos&buscar={Uri.EscapeDataString(product.Nombre)}",authenticated:api.SignedIn);
            var places = businesses["items"]?.AsArray();
            sellerName = places?.FirstOrDefault(x => x?["negocioId"]?.GetValue<int>() == product.NegocioId)?["negocio"]?.ToString() ?? "Negocio registrado";
            seller.Text = sellerName;
            var page = await api.SearchProductsAsync("",1,default);
            related.ItemsSource = page.Items.Where(x => x.NegocioId == product.NegocioId && x.ProductoId != product.ProductoId).Take(4)
                .Select(x => new RelatedProduct(x.Nombre,Ui.Price(x.Precio),new Command(async () => await Navigation.PushAsync(new ProductDetailPage(api,x,cart,showOrders))))).ToArray();
        }
        catch (Exception ex) { Ui.Announce(status,ex.Message,true); }
    }
    private async void OrderClicked(object sender, EventArgs e)
    {
        cart.Add(product);
        await DisplayAlertAsync("Carrito",$"{product.Nombre} se agregó. Tienes {cart.Count} producto(s) en el carrito.","Seguir viendo");
    }
    private async void BuyClicked(object sender, EventArgs e)
    {
        if (buying || product.MaximumOrderQuantity == 0) return;
        buying = true;
        buy.IsEnabled = false;
        try
        {
            if (!api.SignedIn && !await AccountPage.ShowAsync(Navigation, api)) return;
            var confirmed = await ConfirmarPedidoPage.ShowAsync(Navigation, api, product, availability.Text);
            if (confirmed is not null)
                await Navigation.PushAsync(new PagoPage(api, PaymentOrigin.From(confirmed), showOrders));
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally
        {
            buying = false;
            buy.IsEnabled = product.MaximumOrderQuantity > 0;
        }
    }
}

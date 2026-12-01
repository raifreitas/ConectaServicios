namespace ConectaServicios.Cliente;

internal sealed record RelatedProduct(string Nombre, string PriceText, Command Open);

internal sealed partial class ProductDetailPage : ContentPage
{
    private readonly ApiClient api;
    private readonly ProductItem product;
    private readonly Action onOrdered;
    private readonly ShoppingCart cart;
    private string sellerName = "Negocio";
    internal ProductDetailPage(ApiClient api, ProductItem product, ShoppingCart cart, Action onOrdered)
    {
        InitializeComponent(); this.api = api; this.product = product; this.cart=cart; this.onOrdered = onOrdered;
        name.Text = product.Nombre; price.Text = Ui.Price(product.Precio);
        productPhoto.Source = ImageSource.FromUri(new Uri(api.ImageUrl("productos", product.ProductoId)));
        availability.Text = product.ControlaStock ? product.StockDisponible switch
        { > 1 => $"{product.StockDisponible} unidades disponibles", 1 => "1 unidad disponible", _ => "Agotado" } : "Disponible";
        availability.TextColor = product.MaximumOrderQuantity > 0 ? Ui.Success : Ui.Muted;
        description.Text = string.IsNullOrWhiteSpace(product.Descripcion) ? "El vendedor aún no añadió una descripción." : product.Descripcion;
        order.IsEnabled = product.MaximumOrderQuantity > 0;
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
                .Select(x => new RelatedProduct(x.Nombre,Ui.Price(x.Precio),new Command(async () => await Navigation.PushAsync(new ProductDetailPage(api,x,cart,onOrdered))))).ToArray();
        }
        catch (Exception ex) { Ui.Announce(status,ex.Message,true); }
    }
    private async void OrderClicked(object sender, EventArgs e)
    {
        cart.Add(product);
        await DisplayAlertAsync("Carrito",$"{product.Nombre} se agregó. Tienes {cart.Count} producto(s) en el carrito.","Seguir viendo");
    }
    private async void CartClicked(object sender,EventArgs e) => await Navigation.PushAsync(new CartPage(api,cart,() => { onOrdered(); return Task.CompletedTask; }));
}

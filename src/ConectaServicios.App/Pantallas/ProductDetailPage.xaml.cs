namespace ConectaServicios.Cliente;

internal sealed record RelatedProduct(string Nombre, string PriceText, ImageSource Photo, Command Open);

internal sealed partial class ProductDetailPage : ContentPage
{
    private readonly ApiClient api;
    private readonly ProductItem product;
    private readonly ShoppingCart cart;
    private readonly Func<Task> showOrders;
    private readonly Func<Task> openSearch;
    private readonly Func<ProductItem, Task> compareProduct;
    private readonly string? whatsappNumber;
    private bool buying;
    private int quantity = 1;
    internal ProductDetailPage(ApiClient api, ProductItem product, ShoppingCart cart, Func<Task> showOrders, Func<Task> openSearch,
        Func<ProductItem, Task> compareProduct)
    {
        InitializeComponent(); this.api = api; this.product = product; this.cart=cart; this.showOrders = showOrders; this.openSearch = openSearch;
        this.compareProduct = compareProduct;
        compare.IsVisible = product.ArticuloId is not null;
        name.Text = Ui.DisplayText(product.Nombre); price.Text = Ui.Price(product.Precio);
        productPhoto.Source = api.ApiImage("productos", product.ProductoId);
        availability.Text = product.ControlaStock ? product.StockDisponible switch
        { > 1 => $"{product.StockDisponible} unidades disponibles", 1 => "1 unidad disponible", _ => "Agotado" } : "Disponible";
        availability.TextColor = product.MaximumOrderQuantity > 0 ? Ui.Success : Ui.Muted;
        socialProof.Text = product.Ventas > 0 ? $"Sin opiniones · {product.Ventas} vendidos" : "Sin opiniones · Sin ventas registradas";
        description.Text = string.IsNullOrWhiteSpace(product.Descripcion) ? "El vendedor aún no añadió una descripción." : Ui.DisplayText(product.Descripcion);
        seller.Text = string.IsNullOrWhiteSpace(product.Negocio) ? $"Negocio #{product.NegocioId}" : Ui.DisplayText(product.Negocio);
        sellerSales.Text = product.VentasNegocio > 0 ? $"{product.VentasNegocio} productos entregados" : "Vendedor en ConectaServicios";
        sellerCardName.Text = seller.Text;
        sellerCardSales.Text = sellerSales.Text;
        sellerInitial.Text = seller.Text[..1].ToUpperInvariant();
        sellerLogo.Source = api.ApiImage("negocios", product.NegocioId);
        whatsappNumber = WhatsAppNumber(product.TelefonoWhatsApp);
        buy.IsEnabled = order.IsEnabled = product.MaximumOrderQuantity > 0;
        UpdateQuantity();
        UpdateFavorite();
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var page = await api.ProductsByBusinessAsync(product.NegocioId, default);
            var recommendations = page.Items.Where(x => x.ProductoId != product.ProductoId)
                .OrderByDescending(x => x.CategoriaId == product.CategoriaId).Take(4)
                .Select(x => new RelatedProduct(Ui.DisplayText(x.Nombre),Ui.Price(x.Precio),api.ApiImage("productos",x.ProductoId),
                    new Command(async () => await Navigation.PushAsync(new ProductDetailPage(api,x,cart,showOrders,openSearch,compareProduct))))).ToArray();
            related.ItemsSource = recommendations;
            relatedHeading.IsVisible = related.IsVisible = recommendations.Length > 0;
            sellerPreview.Children.Clear();
            foreach (var item in page.Items.Where(x => x.ProductoId != product.ProductoId).Take(2))
            {
                sellerPreview.Children.Add(new BoxView { HeightRequest = 1, Color = Ui.Line });
                var row = new Grid { ColumnDefinitions = { new ColumnDefinition(78), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12, Padding = new Thickness(0, 12) };
                var image = new Image { Source = api.ApiImage("productos", item.ProductoId), Aspect = Aspect.AspectFit, HeightRequest = 74, WidthRequest = 74 };
                var details = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
                details.Children.Add(new Label { Text = Ui.DisplayText(item.Nombre), FontSize = 13, MaxLines = 2 });
                details.Children.Add(new Label { Text = Ui.Price(item.Precio), FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Ui.Teal });
                row.Add(image);
                row.Add(details, 1);
                sellerPreview.Children.Add(row);
            }
            if (sellerPreview.Children.Count > 0)
                sellerPreview.Children.Add(new BoxView { HeightRequest = 1, Color = Ui.Line });
        }
        catch (Exception ex) { Ui.Announce(status,ex.Message,true); }
    }
    private void DetailScrolled(object sender, ScrolledEventArgs e)
    {
        var progress = (float)Math.Clamp(e.ScrollY / 180, 0, 1);
        compactHeader.BackgroundColor = Ui.Header.WithAlpha(progress);
        foreach (var button in new[] { backButton, searchButton, whatsappButton })
        {
            button.BackgroundColor = Ui.Surface.WithAlpha(1 - progress);
            button.TextColor = Ui.Ink;
        }
    }
    private async void BackClicked(object sender, EventArgs e) => await Navigation.PopAsync();
    private async void SellerClicked(object sender, EventArgs e) => await OpenSellerAsync();
    private async void SellerCardTapped(object sender, TappedEventArgs e) => await OpenSellerAsync();
    private Task OpenSellerAsync() => Navigation.PushAsync(new SellerPage(api, product, cart, showOrders, openSearch, compareProduct));
    private async void CompareClicked(object? sender, EventArgs e)
    {
        compare.IsEnabled = false;
        try { await compareProduct(product); }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { compare.IsEnabled = true; }
    }
    private void LessClicked(object sender, EventArgs e) { if (quantity > 1) quantity--; UpdateQuantity(); }
    private void MoreClicked(object sender, EventArgs e) { if (quantity < product.MaximumOrderQuantity) quantity++; UpdateQuantity(); }
    private void UpdateQuantity()
    {
        quantityText.Text = "Cantidad";
        quantityValue.Text = quantity.ToString();
        less.IsEnabled = quantity > 1;
        more.IsEnabled = quantity < product.MaximumOrderQuantity;
    }
    private string FavoriteKey => $"ConectaServicios.FavoritoProducto.{product.ProductoId}";
    private void UpdateFavorite()
    {
        var saved = Microsoft.Maui.Storage.Preferences.Default.Get(FavoriteKey, false);
        favorite.Text = saved ? "♥" : "♡";
        SemanticProperties.SetDescription(favorite, saved ? "Quitar producto guardado en este dispositivo" : "Guardar producto en este dispositivo");
    }
    private void FavoriteClicked(object sender, EventArgs e)
    {
        var preferences = Microsoft.Maui.Storage.Preferences.Default;
        preferences.Set(FavoriteKey, !preferences.Get(FavoriteKey, false));
        UpdateFavorite();
    }
    private async void SearchClicked(object sender, EventArgs e) => await openSearch();
    private async void WhatsAppClicked(object sender, EventArgs e)
    {
        if (whatsappNumber is null)
        {
            await DisplayAlertAsync("WhatsApp", "Este negocio aún no registró un número de contacto válido.", "Cerrar");
            return;
        }
        var message = $"Hola, me interesa {Ui.DisplayText(product.Nombre)} de {seller.Text}.";
        try { await Microsoft.Maui.ApplicationModel.Launcher.Default.OpenAsync(
            new Uri($"https://wa.me/{whatsappNumber}?text={Uri.EscapeDataString(message)}")); }
        catch (Exception ex) { await DisplayAlertAsync("WhatsApp", $"No se pudo abrir el chat: {ex.Message}", "Cerrar"); }
    }
    private static string? WhatsAppNumber(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        if (phone.TrimStart().StartsWith('+') && digits.Length is >= 7 and <= 15) return digits;
        if (digits.Length == 11 && digits.StartsWith("51")) return digits;
        return digits.Length == 9 && digits[0] == '9' ? "51" + digits : null;
    }
    private async void OrderClicked(object sender, EventArgs e)
    {
        var previousCount = cart.Count;
        cart.Add(product, quantity);
        var added = cart.Count - previousCount;
        await DisplayAlertAsync("Carrito", added > 0
            ? $"Se agregaron {added} unidad(es) de {Ui.DisplayText(product.Nombre)}. Tienes {cart.Count} producto(s) en el carrito."
            : "Ya tienes la cantidad máxima disponible de este producto en el carrito.", "Seguir viendo");
    }
    private async void BuyClicked(object sender, EventArgs e)
    {
        if (buying || product.MaximumOrderQuantity == 0) return;
        buying = true;
        buy.IsEnabled = false;
        try
        {
            if (!api.SignedIn && !await AccountPage.ShowAsync(Navigation, api)) return;
            var confirmed = await ConfirmarPedidoPage.ShowAsync(Navigation, api, product, availability.Text, quantity);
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

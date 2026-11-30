namespace ConectaServicios.Cliente;

internal sealed record CartBusinessOption(int Id, string Display);
internal sealed record CartLine(string Name, string Business, string Price, int Quantity, Command Decrease, Command Increase);

internal sealed partial class CartPage : ContentPage
{
    private readonly ApiClient api;
    private readonly ShoppingCart cart;
    private readonly Func<Task> onOrdered;
    internal CartPage(ApiClient api,ShoppingCart cart,Func<Task> onOrdered)
    { InitializeComponent(); this.api=api; this.cart=cart; this.onOrdered=onOrdered; Refresh(); }
    protected override void OnAppearing() { base.OnAppearing(); cart.Changed+=Refresh; Refresh(); }
    protected override void OnDisappearing() { cart.Changed-=Refresh; base.OnDisappearing(); }
    private void Refresh()
    {
        var selected=(business.SelectedItem as CartBusinessOption)?.Id;
        lines.ItemsSource=cart.Lines.Select(x=>new CartLine(x.Product.Nombre,$"Negocio #{x.Product.NegocioId}",
            $"{Ui.Price(x.Product.Precio)} · subtotal {Ui.Price(x.Product.Precio*x.Quantity)}",x.Quantity,
            new Command(()=>cart.Set(x.Product,x.Quantity-1)),new Command(()=>cart.Set(x.Product,x.Quantity+1)))).ToArray();
        var businesses=cart.Lines.GroupBy(x=>x.Product.NegocioId).Select(g=>new CartBusinessOption(g.Key,$"Negocio #{g.Key} · {g.Sum(x=>x.Quantity)} producto(s)" )).ToArray();
        business.ItemsSource=businesses;
        business.SelectedItem=businesses.FirstOrDefault(x=>x.Id==selected) ?? businesses.FirstOrDefault();
        total.Text=$"Total del carrito: {Ui.Price(cart.Lines.Sum(x=>x.Product.Precio*x.Quantity))}";
        hint.Text=cart.Count==0 ? "Tu carrito está vacío. Busca productos para agregarlos." : "Cada negocio se confirma y paga por separado.";
        business.IsVisible=checkout.IsVisible=cart.Count>0;
        checkout.IsEnabled=cart.Count>0;
    }
    private async void CheckoutClicked(object sender,EventArgs e)
    {
        if(business.SelectedItem is not CartBusinessOption selected) return;
        if(!api.SignedIn && !await AccountPage.ShowAsync(Navigation,api)) return;
        await Navigation.PushAsync(new CartCheckoutPage(api,cart,selected.Id,async () => { await onOrdered(); Refresh(); }));
    }
}

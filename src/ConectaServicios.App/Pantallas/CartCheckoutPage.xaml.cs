using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

internal sealed record CartDestination(int Id, string Display);

internal sealed partial class CartCheckoutPage : ContentPage
{
    private readonly ApiClient api;
    private readonly ShoppingCart cart;
    private readonly int businessId;
    private readonly Func<Task> onOrdered;
    private OrderRequest? submission;
    internal CartCheckoutPage(ApiClient api,ShoppingCart cart,int businessId,Func<Task> onOrdered)
    { InitializeComponent(); this.api=api; this.cart=cart; this.businessId=businessId; this.onOrdered=onOrdered; RefreshSummary(); }
    protected override async void OnAppearing() { base.OnAppearing(); await LoadDestinationsAsync(); }
    private void RefreshSummary()
    {
        var items=cart.Lines.Where(x=>x.Product.NegocioId==businessId).ToArray();
        summary.Text=string.Join("\n",items.Select(x=>$"{x.Quantity} × {x.Product.Nombre} · {Ui.Price(x.Quantity*x.Product.Precio)}"))
            + $"\nTotal: {Ui.Price(items.Sum(x=>x.Quantity*x.Product.Precio))}";
    }
    private async void DeliveryChanged(object sender,EventArgs e) => await LoadDestinationsAsync();
    private async void AddressClicked(object sender,EventArgs e) => await new GestionApp(api,Navigation).OpenAddressesAsync();
    private async Task LoadDestinationsAsync()
    {
        destination.ItemsSource=null;
        newAddress.IsVisible=delivery.SelectedIndex==1;
        if(delivery.SelectedIndex<0) return;
        try
        {
            CartDestination[] choices;
            if(delivery.SelectedIndex==1)
            {
                var addresses=await api.ReadAsync("api/cuenta/direcciones");
                choices=addresses.AsArray().Select(x=>new CartDestination(x!["direccionId"]!.GetValue<int>(),x["linea"]?.ToString() ?? "Dirección" )).ToArray();
            }
            else
            {
                var sites=await api.ReadAsync($"api/catalogo/negocios/{businessId}/sedes-recojo",authenticated:api.SignedIn);
                choices=sites.AsArray().Select(x=>new CartDestination(x!["sedeId"]!.GetValue<int>(),
                    $"{x["nombre"]} · {x["direccion"]}")).ToArray();
            }
            destination.ItemsSource=choices;
            if(choices.Length>0) destination.SelectedIndex=0;
            else Ui.Announce(status,delivery.SelectedIndex==1 ? "Agrega una dirección en Mi cuenta antes de continuar." : "No hay sedes publicadas para recoger este producto.");
        }
        catch(Exception ex) { Ui.Announce(status,ex.Message,true); }
    }
    private async void ConfirmClicked(object sender,EventArgs e)
    {
        if(destination.SelectedItem is not CartDestination chosen || delivery.SelectedIndex<0) { Ui.Announce(status,"Elige cómo recibirás los productos y una ubicación."); return; }
        confirm.IsEnabled=false;
        try
        {
            var lines=cart.Lines.Where(x=>x.Product.NegocioId==businessId).Select(x=>new OrderLine(x.Product.ProductoId,x.Quantity)).ToArray();
            if(lines.Length==0) return;
            string mode=delivery.SelectedIndex==0 ? "RECOJO" : "DOMICILIO";
            var request=submission ??=new OrderRequest(businessId,Guid.NewGuid(),lines,mode,mode=="DOMICILIO"?chosen.Id:null,mode=="RECOJO"?chosen.Id:null);
            delivery.IsEnabled=destination.IsEnabled=false;
            var result=await api.PlaceOrderAsync(request);
            cart.RemoveBusiness(businessId);
            await DisplayAlertAsync("Productos confirmados",$"Pedido #{result.ReservaProductoId} · {Ui.Price(result.Total)}. Puedes pagarlo desde Pedidos.","Ver pedidos");
            await onOrdered();
            await Navigation.PopToRootAsync();
        }
        catch(Exception ex)
        {
            if(ex is ApiError error && (int)error.Status<500) { submission=null; delivery.IsEnabled=destination.IsEnabled=true; }
            Ui.Announce(status,$"{ex.Message} Si la respuesta fue incierta, reintenta este mismo pedido o consulta Pedidos.",true);
        }
        finally { confirm.IsEnabled=true; }
    }
}

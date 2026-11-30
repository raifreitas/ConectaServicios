using System.Globalization;
using System.Text.Json;

namespace ConectaServicios.Cliente;

internal sealed record MapLocation(int ItemId,int NegocioId,int SedeId,string Nombre,string Negocio,string Sede,string Direccion,decimal? Latitud,decimal? Longitud,decimal Precio)
{ public string Display => $"{Nombre} · {Negocio} · {Sede}"; }
internal sealed record MapResults(MapLocation[] Items,int Total,int Pagina,int TamanoPagina);

internal sealed partial class MapaPage : ContentPage
{
    private readonly ApiClient api;
    private readonly bool products;
    private int page = 1;
    private Location? userLocation;
    private readonly int[] radii = [10,30,50,100];
    private CancellationTokenSource? loading;
    internal MapaPage(ApiClient api,bool products,string search,Location? location=null,int radiusMeters=100)
    {
        InitializeComponent(); this.api=api; this.products=products; query.Text=search; userLocation=location;
        int radiusIndex=Array.IndexOf(radii,radiusMeters);
        radius.SelectedIndex=radiusIndex>=0 ? radiusIndex : 3;
        if(location is not null) locationStatus.Text=$"Buscando a {radii[radius.SelectedIndex]} m de ti · precisión estimada {Math.Round(location.Accuracy ?? 0)} m";
        explanation.Text=products ? "Ubicaciones del negocio. Consulta con el prestador la disponibilidad por sede." : "Sedes con profesionales y horarios asociados al servicio.";
        query.Completed += async (_,_) => { page=1; await LoadAsync(); };
    }
    protected override async void OnAppearing() { base.OnAppearing(); if (selection.ItemsSource is null) await LoadAsync(); }
    protected override void OnDisappearing() { loading?.Cancel(); base.OnDisappearing(); }
    private async void SearchClicked(object sender,EventArgs e) { page=1; await LoadAsync(); }
    private async void LocateClicked(object sender,EventArgs e)
    {
        locate.IsEnabled=false;
        locationStatus.Text="Obteniendo ubicación…";
        try
        {
            var request=new GeolocationRequest(GeolocationAccuracy.Best,TimeSpan.FromSeconds(12));
            var found=await Geolocation.Default.GetLocationAsync(request);
            if(found is null) { locationStatus.Text="No se pudo obtener la ubicación. Comprueba los permisos de Windows."; return; }
            userLocation=found;
            locationStatus.Text=$"Buscando a {radii[radius.SelectedIndex]} m de ti · precisión estimada {Math.Round(found.Accuracy ?? 0)} m";
            page=1; await LoadAsync();
        }
        catch(Exception ex) when(ex is FeatureNotSupportedException or FeatureNotEnabledException or PermissionException)
        { locationStatus.Text="Ubicación no disponible. Activa los permisos y servicios de ubicación de Windows."; }
        catch(Exception) { locationStatus.Text="No se pudo obtener tu ubicación. Inténtalo de nuevo."; }
        finally { locate.IsEnabled=true; }
    }
    private async void RadiusChanged(object sender,EventArgs e)
    {
        if(radius.SelectedIndex<0) return;
        if(userLocation is null) { locationStatus.Text=$"Radio: {radii[radius.SelectedIndex]} m. Activa tu ubicación para aplicarlo."; return; }
        locationStatus.Text=$"Buscando a {radii[radius.SelectedIndex]} m de ti · precisión estimada {Math.Round(userLocation.Accuracy ?? 0)} m";
        page=1; await LoadAsync();
    }
    private async void PreviousClicked(object sender,EventArgs e) { if(page>1) { page--; await LoadAsync(); } }
    private async void NextClicked(object sender,EventArgs e) { page++; await LoadAsync(); }
    private async Task LoadAsync()
    {
        loading?.Cancel(); using var current=new CancellationTokenSource(); loading=current;
        Ui.Announce(status,"Buscando ubicaciones…"); selection.ItemsSource=null; map.Source=null; detail.IsEnabled=false;
        previous.IsEnabled=next.IsEnabled=false;
        try
        {
            string nearby=userLocation is null ? "" : $"&latitud={userLocation.Latitude.ToString(CultureInfo.InvariantCulture)}&longitud={userLocation.Longitude.ToString(CultureInfo.InvariantCulture)}&radioMetros={radii[radius.SelectedIndex]}";
            var node=await api.ReadAsync($"api/catalogo/mapa?tipo={(products ? "productos" : "servicios")}&buscar={Uri.EscapeDataString(query.Text?.Trim() ?? "")}&pagina={page}{nearby}",current.Token,false);
            var result=node.Deserialize<MapResults>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            current.Token.ThrowIfCancellationRequested(); selection.ItemsSource=result.Items;
            pageInfo.Text=$"{page} / {Math.Max(1,(result.Total+49)/50)}";
            previous.IsEnabled=page>1; next.IsEnabled=page*50<result.Total;
            if(result.Items.Length>0) selection.SelectedIndex=0;
            else Ui.Announce(status,userLocation is null ? "No hay ubicaciones comerciales para esta búsqueda." : $"No hay ubicaciones comerciales a {radii[radius.SelectedIndex]} m. Prueba otro radio.");
        }
        catch(Exception) when(current.IsCancellationRequested) { }
        catch(Exception ex) { Ui.Announce(status,ex.Message,true); }
        finally { if(ReferenceEquals(loading,current)) loading=null; }
    }
    private void SelectionChanged(object sender,EventArgs e)
    {
        if(selection.SelectedItem is not MapLocation item) { address.Text=""; detail.IsEnabled=false; return; }
        address.Text=$"{item.Negocio} · {item.Sede}\n{item.Direccion} · {Ui.Price(item.Precio)}"; detail.IsEnabled=true;
        if(item.Latitud is not decimal lat || item.Longitud is not decimal lon) { map.Source=null; Ui.Announce(status,"Esta sede aún no tiene coordenadas publicadas. Puedes consultar su dirección y detalle."); return; }
        string N(decimal value) => value.ToString(CultureInfo.InvariantCulture);
        string bbox=$"{N(Math.Max(-180,lon-.006m))},{N(Math.Max(-90,lat-.004m))},{N(Math.Min(180,lon+.006m))},{N(Math.Min(90,lat+.004m))}";
        Ui.Announce(status,"Cargando mapa… Requiere conexión a Internet.");
        map.Source=$"https://www.openstreetmap.org/export/embed.html?bbox={Uri.EscapeDataString(bbox)}&layer=mapnik&marker={N(lat)},{N(lon)}";
    }
    private void MapNavigated(object sender,WebNavigatedEventArgs e)
    {
        if(selection.SelectedItem is not MapLocation { Latitud:not null, Longitud:not null }) return;
        Ui.Announce(status,e.Result==WebNavigationResult.Success ? "Mapa © colaboradores de OpenStreetMap" : "No se pudo cargar el mapa. Comprueba Internet; la dirección sigue disponible.",e.Result!=WebNavigationResult.Success);
    }
    private async void DetailClicked(object sender,EventArgs e)
    {
        if(selection.SelectedItem is not MapLocation item) return;
        detail.IsEnabled=false;
        try
        {
            if(!products) await new GestionApp(api,Navigation).ServiceDetails(item.ItemId);
            else await DisplayAlertAsync(item.Nombre,$"{item.Negocio}\n{item.Direccion}\n{Ui.Price(item.Precio)}\nBusca este producto en el catálogo para hacer el pedido.","Aceptar");
        }
        catch(Exception ex) { Ui.Announce(status,ex.Message,true); }
        finally { detail.IsEnabled=true; }
    }
}

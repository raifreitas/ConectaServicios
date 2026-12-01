using System.Globalization;
using System.Text.Json;

namespace ConectaServicios.Cliente;

internal sealed partial class MapaPage : ContentPage
{
    private static readonly int?[] Radios = [null, 100, 500, 1000, 5000];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<Task<string>> Plantilla = new(LeerMapaAsync);
    private readonly ApiClient api;
    private readonly Location? location;
    private string search;
    private bool visible;
    private LimitesMapa? bounds;
    private readonly HashSet<int> visibleSites = [];
    private int? selectedSite;
    private CancellationTokenSource? pinsRequest;
    private CancellationTokenSource? sheetRequest;
    private bool openingBusiness;

    internal MapaPage(ApiClient api, string search, Location? location)
    {
        this.api = api;
        this.search = search;
        this.location = location;
        InitializeComponent();
#if ANDROID
        map.HandlerChanged += (_, _) =>
        {
            // El WebView no debe retener una capa GL al salir del mapa en Android.
            if (map.Handler?.PlatformView is Android.Webkit.WebView webView)
                webView.SetLayerType(Android.Views.LayerType.Software, null);
        };
#endif
        radius.SelectedIndex = 0;
        radius.IsVisible = location is not null;
        locationStatus.Text = location is null ? "Iquitos · Sin ubicación" : "Mi ubicación activa";
        filter.Text = search + " ×";
        filter.IsVisible = search.Length != 0;
        SemanticProperties.SetDescription(filter, "Quitar filtro " + search);
        Ui.Announce(status, "Cargando mapa…");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
        if (map.Source is not null) return;
        try
        {
            var html = await Plantilla.Value;
            if (!visible) return;
            var datos = location is null ? null : new { location.Latitude, location.Longitude };
            map.Source = new HtmlWebViewSource { Html = html.Replace("/* ubicacion */", JsonSerializer.Serialize(datos, Json)) };
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
    }

    protected override void OnDisappearing()
    {
        visible = false;
        pinsRequest?.Cancel();
        sheetRequest?.Cancel();
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (!sheet.IsVisible) return base.OnBackButtonPressed();
        HideSheet();
        return true;
    }

    private async void MapNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return;
        if (uri.Host != "mapa.conectaservicios.invalid") return;
        e.Cancel = true;
        if (!visible || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return;

        string[] parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["sede", var site] && int.TryParse(site, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            && visibleSites.Contains(id))
        {
            await SelectSiteAsync(id);
        }
        else if (parts is ["ventana", var south, var west, var north, var east]
            && Number(south, -90, 90, out var sur) && Number(west, -180, 180, out var oeste)
            && Number(north, -90, 90, out var norte) && Number(east, -180, 180, out var este)
            && sur < norte && oeste < este)
        {
            var area = new LimitesMapa(sur, oeste, norte, este);
            if (area == bounds) return;
            bounds = area;
            await LoadPinsAsync();
        }
    }

    private static bool Number(string value, double min, double max, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && result >= min && result <= max;

    private async Task LoadPinsAsync()
    {
        if (!visible || bounds is not { } area || radius.SelectedIndex < 0) return;
        pinsRequest?.Cancel();
        using var request = new CancellationTokenSource();
        pinsRequest = request;
        try
        {
            var result = await api.MapBusinessesAsync(area, search, location, Radios[radius.SelectedIndex], request.Token);
            request.Token.ThrowIfCancellationRequested();
            visibleSites.Clear();
            visibleSites.UnionWith(result.Sedes.Select(x => x.SedeId));
            var pins = result.Sedes.Select(x => new { x.SedeId, x.Latitud, x.Longitud, x.Nombre, x.Sede, x.Vinculo });
            await map.EvaluateJavaScriptAsync($"mostrarSedes({JsonSerializer.Serialize(pins, Json)})");
            request.Token.ThrowIfCancellationRequested();
            string total = result.Sedes.Length switch { 0 => "No hay sedes en esta zona.", 1 => "1 sede", _ => $"{result.Sedes.Length} sedes" };
            Ui.Announce(status, result.HayMas ? "100 sedes visibles. Acerca el mapa para ver más." : total);
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { if (ReferenceEquals(pinsRequest, request)) pinsRequest = null; }
    }

    private async Task SelectSiteAsync(int id)
    {
        if (id == selectedSite) return;
        sheetRequest?.Cancel();
        using var request = new CancellationTokenSource();
        sheetRequest = request;
        selectedSite = id;
        openBusiness.IsEnabled = false;
        try
        {
            var ficha = await api.BusinessSiteAsync(id, search, location, 1, request.Token);
            var bitmap = await LogoNegocio.LoadAsync(api, ficha, request.Token);
            request.Token.ThrowIfCancellationRequested();
            businessName.Text = ficha.Nombre;
            initial.Text = LogoNegocio.Initial(ficha.Nombre);
            logo.Source = bitmap;
            initial.IsVisible = bitmap is null;
            relationship.Text = ficha.Etiqueta;
            relationship.IsVisible = ficha.Etiqueta is not null;
            categories.Text = NegocioPublicoPage.Categories(ficha);
            address.Text = $"{ficha.Sede} · {ficha.Direccion}" + (ficha.DistanciaMetros is double distance ? $" · {Ui.Distance(distance)}" : "");
            offers.Clear();
            foreach (var item in ficha.Items) offers.Add(NegocioPublicoPage.OfferRow(item));
            if (ficha.Total == 0) offers.Add(Ui.Text("Sin oferta publicada en esta sede.", 13, Ui.Muted));
            if (ficha.Total > ficha.Items.Length) offers.Add(Ui.Text($"{ficha.Total} coincidencias. Consulta la oferta en Ver negocio.", 13, Ui.Muted));
            openBusiness.IsEnabled = true;
            bool animate = !sheet.IsVisible;
            sheet.IsVisible = true;
            if (animate)
            {
                sheet.TranslationY = 80;
                await sheet.TranslateToAsync(0, 0, 180, Easing.CubicOut);
            }
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex) { HideSheet(); Ui.Announce(status, ex.Message, true); }
        finally { if (ReferenceEquals(sheetRequest, request)) sheetRequest = null; }
    }

    private void HideSheet()
    {
        sheetRequest?.Cancel();
        selectedSite = null;
        sheet.IsVisible = false;
    }

    private void CloseSheet(object sender, EventArgs e) => HideSheet();

    private async void OpenBusiness(object sender, EventArgs e)
    {
        if (openingBusiness || !openBusiness.IsEnabled || selectedSite is not int id) return;
        openingBusiness = true;
        try { await Navigation.PushAsync(new NegocioPublicoPage(api, id, location)); }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { openingBusiness = false; }
    }

    private async void ClearFilter(object sender, EventArgs e)
    {
        search = "";
        filter.IsVisible = false;
        HideSheet();
        await LoadPinsAsync();
    }

    private async void RadiusChanged(object sender, EventArgs e)
    {
        if (location is null || bounds is null || radius.SelectedIndex < 0) return;
        HideSheet();
        try
        {
            await map.EvaluateJavaScriptAsync($"mostrarRadio({JsonSerializer.Serialize(Radios[radius.SelectedIndex])})");
            await LoadPinsAsync();
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
    }

    private static async Task<string> LeerMapaAsync()
    {
        static async Task<string> Asset(string nombre)
        {
            using var archivo = new StreamReader(await FileSystem.OpenAppPackageFileAsync($"mapa/{nombre}"));
            return await archivo.ReadToEndAsync();
        }
        var archivos = await Task.WhenAll(Asset("negocios.html"), Asset("leaflet.css"), Asset("leaflet.js"));
        return archivos[0].Replace("/* leaflet CSS */", archivos[1]).Replace("/* leaflet JS */", archivos[2]);
    }
}

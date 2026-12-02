using System.Globalization;
using System.Text.Json;

namespace ConectaServicios.Cliente;

internal sealed partial class MapaPage : ContentPage
{
    private static readonly int?[] Radios = [null, 100, 500, 1000, 5000];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<Task<string>> Plantilla = new(LeerMapaAsync);
    private static readonly SemaphoreSlim LocationListener = new(1);
    private readonly ApiClient api;
    private Location? location;
    private Location? pinsLocation;
    private CancellationTokenSource? tracking;
    private Window? trackingWindow;
    private bool askedLocationPermission;
    private string search;
    private int? articleId;
    private bool visible;
    private LimitesMapa? bounds;
    private readonly HashSet<int> visibleSites = [];
    private int? selectedSite;
    private CancellationTokenSource? pinsRequest;
    private CancellationTokenSource? sheetRequest;
    private bool openingBusiness;

    internal MapaPage(ApiClient api, string search, ProductItem? comparedProduct = null)
    {
        this.api = api;
        this.search = search;
        articleId = comparedProduct?.ArticuloId;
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
        radius.IsVisible = false;
        locationStatus.Text = "Buscando tu ubicación…";
        var filterName = comparedProduct?.Nombre ?? search;
        filter.Text = filterName + " ×";
        filter.IsVisible = filterName.Length != 0;
        SemanticProperties.SetDescription(filter, "Quitar filtro " + filterName);
        Ui.Announce(status, "Cargando mapa…");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
        trackingWindow = Window;
        if (trackingWindow is not null)
        {
            trackingWindow.Stopped += WindowStopped;
            trackingWindow.Resumed += WindowResumed;
        }
        StartTracking();
        if (map.Source is not null) return;
        try
        {
            var html = await Plantilla.Value;
            if (!visible) return;
            map.Source = new HtmlWebViewSource { Html = html };
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
    }

    protected override void OnDisappearing()
    {
        visible = false;
        if (trackingWindow is not null)
        {
            trackingWindow.Stopped -= WindowStopped;
            trackingWindow.Resumed -= WindowResumed;
            trackingWindow = null;
        }
        StopTracking();
        pinsRequest?.Cancel();
        sheetRequest?.Cancel();
        base.OnDisappearing();
    }

    private void WindowStopped(object? sender, EventArgs e) => StopTracking();

    private void WindowResumed(object? sender, EventArgs e)
    {
        if (visible) StartTracking();
    }

    private void StopTracking()
    {
        var session = tracking;
        tracking = null;
        session?.Cancel();
        location = null;
        pinsLocation = null;
        radius.IsVisible = false;
    }

    private async void StartTracking()
    {
        if (tracking is not null) return;
        using var session = new CancellationTokenSource();
        tracking = session;
        var ct = session.Token;
        var geolocation = Geolocation.Default;
        bool usingListener = false;
        bool subscribed = false;

        void LocationChanged(object? sender, GeolocationLocationChangedEventArgs e) =>
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (!ct.IsCancellationRequested) _ = UpdateLocationAsync(e.Location);
            });

        void ListeningFailed(object? sender, GeolocationListeningFailedEventArgs e) =>
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (ct.IsCancellationRequested) return;
                _ = LocationUnavailableAsync("Ubicación interrumpida · Vuelve a abrir el mapa para reintentar");
                session.Cancel();
            });

        try
        {
            locationStatus.Text = "Buscando tu ubicación…";
            await RenderLocationAsync();
            if (radius.SelectedIndex > 0) _ = LoadPinsAsync();
            await LocationListener.WaitAsync(ct);
            usingListener = true;
            ct.ThrowIfCancellationRequested();
            if (!geolocation.IsEnabled)
            {
                await LocationUnavailableAsync("Ubicación desactivada · Actívala en los ajustes del dispositivo");
                return;
            }
            if (askedLocationPermission && await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
            {
                ct.ThrowIfCancellationRequested();
                await LocationUnavailableAsync("Ubicación sin permiso · Puedes habilitarla en Ajustes");
                return;
            }

            askedLocationPermission = true;
            geolocation.LocationChanged += LocationChanged;
            geolocation.ListeningFailed += ListeningFailed;
            subscribed = true;
            var started = await geolocation.StartListeningForegroundAsync(new(GeolocationAccuracy.High, TimeSpan.FromSeconds(2)));
            ct.ThrowIfCancellationRequested();
            if (!started)
            {
                await LocationUnavailableAsync("Ubicación no disponible · Revisa el permiso en Ajustes");
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(18), ct);
            if (location is null && geolocation.IsListeningForeground)
                locationStatus.Text = "Buscando señal de ubicación… Puedes explorar el mapa";
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (PermissionException) when (!ct.IsCancellationRequested)
        { await LocationUnavailableAsync("Ubicación sin permiso · Puedes habilitarla en Ajustes"); }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested) await LocationUnavailableAsync("Ubicación no disponible en este dispositivo");
        }
        finally
        {
            try
            {
                if (subscribed)
                {
                    geolocation.LocationChanged -= LocationChanged;
                    geolocation.ListeningFailed -= ListeningFailed;
                    geolocation.StopListeningForeground();
                }
            }
            finally
            {
                if (usingListener) LocationListener.Release();
                if (ReferenceEquals(tracking, session)) tracking = null;
            }
        }
    }

    private async Task UpdateLocationAsync(Location current)
    {
        if (!visible) return;
        bool reload = pinsLocation is null || (radius.SelectedIndex > 0 &&
            Location.CalculateDistance(pinsLocation, current, DistanceUnits.Kilometers) >= 0.025);
        location = current;
        radius.IsVisible = true;
        locationStatus.Text = current.Accuracy is > 0 and var accuracy ? $"Ubicación en vivo · ±{accuracy:0} m" : "Ubicación en vivo";
        await RenderLocationAsync();
        if (reload) await LoadPinsAsync();
    }

    private async Task LocationUnavailableAsync(string message)
    {
        bool hadLocation = location is not null;
        location = null;
        pinsLocation = null;
        radius.IsVisible = false;
        locationStatus.Text = message;
        await RenderLocationAsync();
        if (hadLocation) await LoadPinsAsync();
    }

    private async Task RenderLocationAsync()
    {
        if (!visible || bounds is null) return;
        var data = location is { } position ? new { position.Latitude, position.Longitude } : null;
        try { await map.EvaluateJavaScriptAsync($"mostrarUbicacion({JsonSerializer.Serialize(data, Json)})"); }
        catch (Exception ex) { if (visible) Ui.Announce(status, ex.Message, true); }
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
            bool firstView = bounds is null;
            bounds = area;
            if (firstView && location is not null) await RenderLocationAsync();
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
            pinsLocation = location;
            var result = await api.MapBusinessesAsync(area, search, location, location is null ? null : Radios[radius.SelectedIndex], request.Token, articleId);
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
            var ficha = await api.BusinessSiteAsync(id, search, location, 1, request.Token, articleId);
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
        articleId = null;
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

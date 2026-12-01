using System.Globalization;

namespace ConectaServicios.Cliente;

internal sealed class NegocioPublicoPage : ContentPage
{
    private readonly ApiClient api;
    private readonly int sedeId;
    private readonly Location? location;
    private readonly VerticalStackLayout content = new() { Spacing = 10, Padding = new Thickness(16, 10) };
    private readonly Label status = Ui.Status();
    private CancellationTokenSource? request;
    private bool loaded;

    internal NegocioPublicoPage(ApiClient api, int sedeId, Location? location)
    {
        this.api = api;
        this.sedeId = sedeId;
        this.location = location;
        Title = "Ver negocio";
        Content = new ScrollView { Content = content };
        content.Add(status);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!loaded) await LoadAsync(1);
    }

    protected override void OnDisappearing()
    {
        request?.Cancel();
        base.OnDisappearing();
    }

    private async Task LoadAsync(int page)
    {
        if (request is not null) return;
        using var current = new CancellationTokenSource();
        request = current;
        Ui.Announce(status, "Cargando negocio…");
        try
        {
            var ficha = await api.BusinessSiteAsync(sedeId, "", location, page, current.Token);
            var bitmap = await LogoNegocio.LoadAsync(api, ficha, current.Token);
            current.Token.ThrowIfCancellationRequested();
            loaded = true;
            content.Clear();
            content.Add(status);
            Ui.Announce(status, null);
            var icon = bitmap is null ? new Border
            {
                WidthRequest = 56, HeightRequest = 56, HorizontalOptions = LayoutOptions.Start,
                BackgroundColor = Ui.Mint, StrokeThickness = 0,
                Content = new Label { Text = LogoNegocio.Initial(ficha.Nombre), FontSize = 24, HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center, TextColor = Ui.Ink }
            } : (View)new Image { Source = bitmap, WidthRequest = 56, HeightRequest = 56, HorizontalOptions = LayoutOptions.Start };
            var info = new VerticalStackLayout { Spacing = 5 };
            info.Add(icon);
            info.Add(Ui.Text(ficha.Nombre, 22, bold: true));
            if (ficha.Etiqueta is { } etiqueta) info.Add(Ui.Text(etiqueta, 14, Ui.Teal, bold: true));
            if (!string.IsNullOrWhiteSpace(ficha.Descripcion)) info.Add(Ui.Text(ficha.Descripcion));
            info.Add(Ui.Text(Categories(ficha), 14, Ui.Muted));
            info.Add(Ui.Text($"{ficha.Sede} · {ficha.Direccion}", 14));
            if (ficha.DistanciaMetros is double distancia) info.Add(Ui.Text(Ui.Distance(distancia), 14, Ui.Muted));
            content.Add(Ui.Card(info));
            content.Add(Ui.Text("Oferta de esta sede", 18, bold: true));
            if (ficha.Total == 0) content.Add(Ui.Text("Sin oferta publicada en esta sede.", 14, Ui.Muted));
            foreach (var item in ficha.Items) content.Add(OfferRow(item));

            var anterior = Ui.Action("Anterior", primary: false);
            var siguiente = Ui.Action("Siguiente", primary: false);
            anterior.IsEnabled = page > 1;
            siguiente.IsEnabled = page * ficha.TamanoPagina < ficha.Total;
            anterior.Clicked += async (_, _) => await LoadAsync(page - 1);
            siguiente.Clicked += async (_, _) => await LoadAsync(page + 1);
            if (anterior.IsEnabled || siguiente.IsEnabled)
                content.Add(new HorizontalStackLayout { Spacing = 8, Children = { anterior, siguiente } });
        }
        catch (Exception) when (current.IsCancellationRequested) { }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { request = null; }
    }

    internal static string Categories(FichaNegocio ficha) => ficha.Categorias.Length == 0
        ? "Sin categorías publicadas" : string.Join(" · ", ficha.Categorias);

    internal static View OfferRow(OfertaSede item)
    {
        var row = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        string tipo = item.Tipo == "SERVICIO" ? "Servicio" : "Producto";
        row.Add(Ui.Text($"{item.Nombre} · {tipo}", 13));
        row.Add(Ui.Text(Ui.Price(item.Precio), 13, bold: true), 1);
        return row;
    }
}

internal static class LogoNegocio
{
    internal static string Initial(string nombre) => string.IsNullOrWhiteSpace(nombre) ? "?"
        : StringInfo.GetNextTextElement(nombre.Trim()).ToUpper(CultureInfo.CurrentCulture);

    internal static async Task<ImageSource?> LoadAsync(ApiClient api, FichaNegocio ficha, CancellationToken ct)
    {
        if (ficha.LogoUrl is null) return null;
        try
        {
            var bytes = await api.ReadBusinessLogoAsync(ficha.NegocioId, ct);
            return bytes.Length == 0 ? null : ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
        }
        catch (HttpRequestException) { return null; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }
}

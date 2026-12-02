namespace ConectaServicios.Cliente;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<ClientApplication>();
        builder.Services.AddSingleton<ApiClient>();
        return builder.Build();
    }
}

public sealed class ClientApplication : Application
{
    private readonly ApiClient api;
    public ClientApplication(ApiClient api) { this.api = api; Resources.MergedDictionaries.Add(new AppStyles()); }
    protected override Window CreateWindow(IActivationState? activationState)
    {
        UserAppTheme = Preferences.Default.Get("ConectaServicios.Tema", "Sistema") switch
        {
            "Claro" => AppTheme.Light,
            "Oscuro" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
        var navigation = new NavigationPage(new WelcomePage(api))
        {
            BarBackgroundColor = Ui.Paper,
            BarTextColor = Ui.Ink
        };
        navigation.Pushed += (_, args) => AddBackNavigation(args.Page);
        RequestedThemeChanged += (_, _) =>
        {
            navigation.BarBackgroundColor = Ui.Paper;
            navigation.BarTextColor = Ui.Ink;
            foreach (var page in navigation.Navigation.NavigationStack)
            {
                if (page is HomePage home) home.RefreshTheme();
                if (page is PanelPrestadorPage panel) panel.RefreshTheme();
            }
        };
        var window = new Window(navigation) { Title = "ConectaServicios" };
#if WINDOWS
        var display = DeviceDisplay.Current.MainDisplayInfo;
        window.Width = 430;
        window.Height = Math.Clamp(display.Height / display.Density - 100, 530, 800);
        window.MinimumWidth = 360;
        window.MinimumHeight = 530;
#endif
        return window;
    }

    private static void AddBackNavigation(Page page)
    {
        if (page is not ContentPage content || page is HomePage or WelcomePage or ProductDetailPage or PagoPage or ConfirmarPedidoPage or EmitirComprobantePage or FormPage)
            return;
        var original = content.Content;
        if (original is null) return;
        content.Content = null;
        var back = new Button
        {
            Text = "←", BackgroundColor = Colors.Transparent, TextColor = Ui.Teal,
            FontSize = 25, Padding = new Thickness(12, 4), HorizontalOptions = LayoutOptions.Start
        };
        SemanticProperties.SetDescription(back, "Volver a la pantalla anterior");
        back.Clicked += async (_, _) =>
        {
            if (back.IsEnabled && page.Navigation.NavigationStack.Count > 1)
            {
                back.IsEnabled = false;
                try { await page.Navigation.PopAsync(); }
                finally { back.IsEnabled = true; }
            }
        };
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(back);
        layout.Add(original, 0, 1);
        content.Content = layout;
        NavigationPage.SetHasNavigationBar(page, false);
    }
}

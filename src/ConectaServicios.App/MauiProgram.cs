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
        UserAppTheme = AppTheme.Light;
        var navigation = new NavigationPage(new WelcomePage(api))
        {
            BarBackgroundColor = Ui.Paper,
            BarTextColor = Ui.Ink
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
}

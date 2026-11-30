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
        return new Window(navigation)
        {
            Title = "ConectaServicios",
            Width = 430,
            Height = Math.Clamp(DeviceDisplay.Current.MainDisplayInfo.Height / DeviceDisplay.Current.MainDisplayInfo.Density - 100, 530, 800),
            MinimumWidth = 360, MinimumHeight = 530
        };
    }
}

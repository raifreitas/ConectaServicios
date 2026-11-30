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

public sealed class ClientApplication(ApiClient api) : Application
{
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
            Width = 430, Height = 800,
            MinimumWidth = 360, MinimumHeight = 530
        };
    }
}

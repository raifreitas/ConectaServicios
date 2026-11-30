namespace ConectaServicios.Cliente;

internal sealed partial class WelcomePage : ContentPage
{
    private readonly ApiClient api;
    private bool opening;

    internal WelcomePage(ApiClient api)
    {
        this.api = api;
        InitializeComponent();
        login.Clicked += async (_, _) => await OpenCatalogAsync(() => AccountPage.ShowAsync(Navigation, api));
        register.Clicked += async (_, _) => await OpenCatalogAsync(() => AccountPage.ShowAsync(Navigation, api, true));
        explore.Clicked += async (_, _) => await OpenCatalogAsync();
    }

    private async Task OpenCatalogAsync(Func<Task<bool>>? authenticate = null)
    {
        if (opening) return;
        opening = true;
        login.IsEnabled = register.IsEnabled = explore.IsEnabled = false;
        Ui.Announce(message, null);
        try
        {
            if (authenticate is null || await authenticate())
                await Navigation.PushAsync(new HomePage(api));
        }
        catch (Exception ex)
        {
            Ui.Announce(message, ex.Message, true);
        }
        finally
        {
            opening = false;
            login.IsEnabled = register.IsEnabled = explore.IsEnabled = true;
        }
    }
}

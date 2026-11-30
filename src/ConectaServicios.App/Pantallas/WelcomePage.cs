namespace ConectaServicios.Cliente;

internal sealed class WelcomePage : ContentPage
{
    private readonly ApiClient api;
    private readonly Button login = Ui.Action("Ingresar");
    private readonly Button register = Ui.Action("Crear cuenta", false);
    private readonly Button explore = Ui.Action("Explorar catálogo", false);
    private readonly Label message = Ui.Status();
    private bool opening;

    internal WelcomePage(ApiClient api)
    {
        this.api = api;
        Title = "Bienvenido";
        BackgroundColor = Ui.Paper;
        NavigationPage.SetHasNavigationBar(this, false);

        login.Clicked += async (_, _) => await OpenCatalogAsync(() => AccountPage.ShowAsync(Navigation, api));
        register.Clicked += async (_, _) => await OpenCatalogAsync(() => AccountPage.ShowAsync(Navigation, api, startInRegistrationMode: true));
        explore.Clicked += async (_, _) => await OpenCatalogAsync();

        Content = new Grid
        {
            Padding = new Thickness(24),
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 18,
                    VerticalOptions = LayoutOptions.Center,
                    MaximumWidthRequest = 440,
                    Children =
                    {
                        Ui.Text("ConectaServicios", 32, Ui.Teal, true),
                        Ui.Text("Servicios y productos en Iquitos", 20, Ui.Ink),
                        login, register, explore, message
                    }
                }
            }
        };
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

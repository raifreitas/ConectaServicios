namespace ConectaServicios.Cliente;

internal sealed partial class AccountOptionsPage : ContentPage
{
    private readonly ApiClient api;
    private readonly INavigation parentNavigation;
    private readonly Func<bool, Task<bool>> login;
    private readonly Func<Task> openAccount;
    private readonly Func<Task> openManagement;
    private readonly bool sellerMode;
    private readonly Func<Task> switchMode;
    private readonly Func<Task<bool>> toggleLocation;
    private bool locationEnabled;
    private bool busy;
    private bool isSeller;
    internal AccountOptionsPage(ApiClient api, INavigation parentNavigation, Func<bool, Task<bool>> login,
        Func<Task> openAccount, Func<Task> openManagement, Func<Task<bool>> toggleLocation, bool locationEnabled,
        bool sellerMode, Func<Task> switchMode)
    {
        InitializeComponent(); this.api = api; this.parentNavigation = parentNavigation; this.login = login; this.openAccount = openAccount; this.toggleLocation = toggleLocation; this.locationEnabled = locationEnabled;
        this.openManagement = openManagement;
        this.sellerMode = sellerMode;
        this.switchMode = switchMode;
        management.IsVisible = api.SignedIn;
        seller.IsVisible = false;
        notifications.IsVisible = api.SignedIn;
        location.Text = locationEnabled ? "Desactivar ubicación" : "Activar ubicación";
        theme.SelectedIndex = Application.Current?.UserAppTheme switch
        {
            AppTheme.Light => 1,
            AppTheme.Dark => 2,
            _ => 0
        };
    }
    private void ThemeChanged(object sender, EventArgs e)
    {
        if (theme.SelectedIndex < 0 || Application.Current is null) return;
        var choice = theme.SelectedIndex switch { 1 => "Claro", 2 => "Oscuro", _ => "Sistema" };
        Preferences.Default.Set("ConectaServicios.Tema", choice);
        Application.Current.UserAppTheme = theme.SelectedIndex switch
        {
            1 => AppTheme.Light,
            2 => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }
    private async void LocationClicked(object sender, EventArgs e)
    {
        if (busy) return;
        busy = true; location.IsEnabled = false;
        try
        {
            locationEnabled = await toggleLocation();
            location.Text = locationEnabled ? "Desactivar ubicación" : "Activar ubicación";
            Ui.Announce(status, locationEnabled ? "Ubicación activada para búsquedas cercanas." : "Ubicación desactivada.");
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { busy = false; location.IsEnabled = true; }
    }
    protected override async void OnAppearing() { base.OnAppearing(); await LoadAsync(); }
    private async Task LoadAsync()
    {
        if (!api.SignedIn)
        {
            initials.Text = "?"; fullName.Text = "Invitado"; email.Text = "Ingresa o crea una cuenta";
            photo.IsVisible = false; addAccount.Text = "Ingresar o agregar cuenta"; configure.Text = "Crear cuenta"; return;
        }
        try
        {
            var profile = await api.ReadAsync("api/cuenta");
            var name = $"{profile["nombres"]} {profile["apellidoPaterno"]}".Trim();
            fullName.Text = name; email.Text = profile["correo"]?.ToString();
            photo.IsVisible = true;
            accountId = profile["cuentaId"]?.GetValue<int>() ?? 0;
            profilePhoto.Source = api.ApiImage("cuentas", accountId);
            profilePhoto.IsVisible = true;
            initials.Text = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => char.ToUpperInvariant(part[0])));
            isSeller = profile["esPrestador"]?.GetValue<bool>() == true;
            seller.Text = sellerMode ? "Cambiar a modo cliente" : isSeller ? "Cambiar a modo vendedor" : "Empezar a vender";
            seller.IsVisible = api.SignedIn;
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
    }
    private int accountId;
    private async void PhotoClicked(object sender, EventArgs e)
    {
        try { if (accountId > 0) { await new GestionApp(api, parentNavigation).PickAvatarAsync(accountId); await LoadAsync(); } }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
    }
    private async void CloseClicked(object sender, EventArgs e) => await Navigation.PopModalAsync();
    private async void NotificationsClicked(object sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
        await parentNavigation.PushAsync(new NotificationsPage(api));
    }
    private async void ManagementClicked(object sender, EventArgs e)
    {
        if (busy) return;
        busy = true;
        try { await Navigation.PopModalAsync(); await openManagement(); }
        finally { busy = false; }
    }
    private async void SellerClicked(object sender, EventArgs e)
    {
        if (busy || !seller.IsVisible || !api.SignedIn) return;
        busy = true;
        try
        {
            await Navigation.PopModalAsync();
            if (sellerMode || isSeller) await switchMode();
            else await new GestionApp(api, parentNavigation).StartSellerRegistrationAsync();
        }
        catch (Exception ex) { await parentNavigation.NavigationStack.Last().DisplayAlertAsync("Panel del vendedor", ex.Message, "Aceptar"); }
        finally { busy = false; }
    }
    private async void AddAccountClicked(object sender, EventArgs e)
    {
        if (busy) return; busy = true;
        try { await Navigation.PopModalAsync(); await login(false); }
        finally { busy = false; }
    }
    private async void ConfigureClicked(object sender, EventArgs e)
    {
        if (busy) return; busy = true;
        try
        {
            await Navigation.PopModalAsync();
            if (!api.SignedIn) await login(true);
            else await openAccount();
        }
        finally { busy = false; }
    }
}

namespace ConectaServicios.Cliente;

internal sealed partial class AccountOptionsPage : ContentPage
{
    private readonly ApiClient api;
    private readonly INavigation parentNavigation;
    private readonly Func<bool, Task<bool>> login;
    private readonly Func<Task> openAccount;
    private bool busy;
    internal AccountOptionsPage(ApiClient api, INavigation parentNavigation, Func<bool, Task<bool>> login, Func<Task> openAccount)
    {
        InitializeComponent(); this.api = api; this.parentNavigation = parentNavigation; this.login = login; this.openAccount = openAccount;
    }
    protected override async void OnAppearing() { base.OnAppearing(); await LoadAsync(); }
    private async Task LoadAsync()
    {
        if (!api.SignedIn)
        {
            initials.Text = "?"; fullName.Text = "Invitado"; email.Text = "Ingresa o crea una cuenta";
            addAccount.Text = "Ingresar o agregar cuenta"; configure.Text = "Crear cuenta"; return;
        }
        try
        {
            var profile = await api.ReadAsync("api/cuenta");
            var name = $"{profile["nombres"]} {profile["apellidoPaterno"]}".Trim();
            fullName.Text = name; email.Text = profile["correo"]?.ToString();
            initials.Text = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => char.ToUpperInvariant(part[0])));
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
    }
    private async void CloseClicked(object sender, EventArgs e) => await Navigation.PopModalAsync();
    private async void AccountClicked(object sender, EventArgs e) { await Navigation.PopModalAsync(); await openAccount(); }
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
            else await new GestionApp(api, parentNavigation).OpenProfileAsync();
        }
        finally { busy = false; }
    }
}

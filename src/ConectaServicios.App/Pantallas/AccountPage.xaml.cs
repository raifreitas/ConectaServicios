namespace ConectaServicios.Cliente;

internal sealed partial class AccountPage : ContentPage
{
    private readonly ApiClient api;
    private readonly TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool register, busy, closing;

    private AccountPage(ApiClient api, bool startInRegistrationMode)
    {
        this.api = api;
        register = startInRegistrationMode;
        InitializeComponent();
        submit.Clicked += async (_, _) => await SubmitAsync();
        password.Completed += async (_, _) => await SubmitAsync();
        switchMode.Clicked += (_, _) => { register = !register; RenderMode(); };
        back.Clicked += async (_, _) => { if (!busy) await CloseAsync(false); };
        RenderMode();
    }

    internal static async Task<bool> ShowAsync(INavigation navigation, ApiClient api, bool startInRegistrationMode = false)
    {
        var page = new AccountPage(api, startInRegistrationMode);
        await navigation.PushModalAsync(page);
        return await page.completion.Task;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (!closing) completion.TrySetResult(false);
    }

    private async Task CloseAsync(bool signedIn)
    {
        if (closing) return;
        closing = true;
        try
        {
            await Navigation.PopModalAsync();
            completion.TrySetResult(signedIn);
        }
        finally { closing = false; }
    }

    private void RenderMode()
    {
        title.Text = register ? "Crear cuenta de cliente" : "Ingresar a mi cuenta";
        registration.IsVisible = register;
        clientAcceptances.IsVisible = register;
        submit.Text = register ? "Registrarme" : "Ingresar";
        switchMode.Text = register ? "Ya tengo cuenta" : "Crear una cuenta";
        password.Placeholder = register ? "Entre 10 y 128 caracteres" : null;
        password.Text = "";
        Ui.Announce(message, null);
    }

    private async Task SubmitAsync()
    {
        if (busy || closing) return;
        var address = email.Text?.Trim() ?? "";
        var secret = password.Text ?? "";
        if (!System.Net.Mail.MailAddress.TryCreate(address, out var parsed) || parsed.Address != address)
        {
            Ui.Announce(message, "Escribe un correo electrónico válido.", true);
            email.Focus();
            return;
        }
        if (secret.Length == 0 || register && secret.Length < 10)
        {
            Ui.Announce(message, register ? "Usa una contraseña de al menos 10 caracteres." : "Escribe tu contraseña.", true);
            password.Focus();
            return;
        }
        if (register && (string.IsNullOrWhiteSpace(names.Text) || string.IsNullOrWhiteSpace(surname.Text)))
        {
            Ui.Announce(message, "Completa tus nombres y apellido paterno.", true);
            return;
        }
        if (register && (!terms.IsChecked || !privacy.IsChecked))
        {
            Ui.Announce(message, "Acepta los términos y condiciones y el aviso de privacidad.", true);
            return;
        }
        busy = true;
        submit.IsEnabled = switchMode.IsEnabled = back.IsEnabled = false;
        Ui.Announce(message, register ? "Creando tu cuenta…" : "Ingresando…");
        try
        {
            await api.AuthenticateAsync(address, secret, register ? names.Text!.Trim() : null,
                register ? surname.Text!.Trim() : null, string.IsNullOrWhiteSpace(secondSurname.Text) ? null : secondSurname.Text.Trim(),
                register && terms.IsChecked, register && privacy.IsChecked);
            password.Text = "";
            await CloseAsync(true);
        }
        catch (Exception ex) { Ui.Announce(message, ex.Message, true); }
        finally { busy = false; submit.IsEnabled = switchMode.IsEnabled = back.IsEnabled = true; }
    }
}

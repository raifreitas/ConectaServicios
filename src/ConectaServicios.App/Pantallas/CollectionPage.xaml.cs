namespace ConectaServicios.Cliente;

internal sealed record CollectionContent(string Title, string Notice, CardAction[] Actions);

internal sealed partial class CollectionPage : ContentPage
{
    private readonly Func<CancellationToken, Task<CardData[]>> load;
    private CancellationTokenSource? lifetime;
    internal CollectionPage(string title, Func<CancellationToken, Task<CardData[]>> load, string notice = "", params CardAction[] actions)
    {
        InitializeComponent(); Title = title; this.load = load;
        BindingContext = new CollectionContent(title, notice, actions);
    }
    protected override async void OnAppearing() { base.OnAppearing(); await ReloadAsync(); }
    protected override void OnDisappearing() { lifetime?.Cancel(); base.OnDisappearing(); }
    private async void RefreshClicked(object sender, EventArgs e) => await ReloadAsync();
    internal async Task ReloadAsync()
    {
        lifetime?.Cancel(); using var current = new CancellationTokenSource(); lifetime = current;
        items.ItemsSource = null; Ui.Announce(status, "Cargando…");
        try
        {
            var rows = await load(current.Token); current.Token.ThrowIfCancellationRequested();
            items.ItemsSource = rows; Ui.Announce(status, rows.Length == 0 ? "Todavía no hay registros." : null);
        }
        catch (Exception) when (current.IsCancellationRequested) { }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { if (ReferenceEquals(lifetime, current)) lifetime = null; }
    }
}

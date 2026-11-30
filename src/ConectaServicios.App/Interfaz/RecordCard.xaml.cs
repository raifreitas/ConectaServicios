namespace ConectaServicios.Cliente;
public partial class RecordCard : ContentView { public RecordCard() { InitializeComponent(); } }
internal sealed record CardData(string Title, string Detail = "", string Eyebrow = "", string Footnote = "", params CardAction[] Actions);
internal sealed class CardAction
{
 public string Text { get; }
 public string Description { get; }
 public Command Command { get; }
 public CardAction(string text, Func<Task> action, string? description = null)
 {
  Text = text; Description = description ?? text;
  bool busy = false;
  Command = new Command(async () => {
   if (busy) return; busy = true; Command!.ChangeCanExecute();
   try { await action(); }
   catch (Exception ex) { if (Application.Current?.Windows.FirstOrDefault()?.Page is { } page) await page.DisplayAlertAsync("No se pudo completar", ex.Message, "Aceptar"); }
   finally { busy = false; Command!.ChangeCanExecute(); }
  }, () => !busy);
 }
}

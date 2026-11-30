namespace ConectaServicios.Cliente;

internal sealed class ComprobantePage : ContentPage
{
    internal const string SimulationNotice = "SIMULACIÓN LOCAL — SIN VALIDEZ TRIBUTARIA";

    private readonly ApiClient api;
    private readonly PaymentItem payment;
    private readonly Label banner = Ui.Text(SimulationNotice, 17, Colors.White, true);
    private readonly Label status = Ui.Status();
    private readonly VerticalStackLayout fields = new() { Spacing = 12 };
    private readonly Button refresh = Ui.Action("Actualizar", false);
    private ReceiptItem? document;
    private CancellationTokenSource? read;

    internal ComprobantePage(ApiClient api, PaymentItem payment, string originTitle, ReceiptItem? document = null)
    {
        this.api = api;
        this.payment = payment;
        this.document = document;
        Title = "Comprobante";
        BackgroundColor = Ui.Paper;
        var back = Ui.Action("Volver", false);
        back.Clicked += async (_, _) => await Navigation.PopAsync();
        refresh.Clicked += async (_, _) => await LoadAsync();

        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(new VerticalStackLayout { Padding = new Thickness(22, 12), BackgroundColor = Ui.Teal, Children = { banner } });
        layout.Add(new ScrollView { Content = new VerticalStackLayout
        {
            Padding = new Thickness(22, 16), Spacing = 12, MaximumWidthRequest = 650,
            Children =
            {
                Ui.Card(new VerticalStackLayout
                {
                    Spacing = 5,
                    Children =
                    {
                        Ui.Text(originTitle, 20, bold: true),
                        Ui.Text($"Pago #{payment.PagoId} · {Ui.Price(payment.Monto)}", 17)
                    }
                }),
                status, fields, refresh, back
            }
        } }, 0, 1);
        Content = layout;
        if (document is not null) ShowDocument(document);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (document is null) await LoadAsync();
    }

    protected override void OnDisappearing()
    {
        read?.Cancel();
        base.OnDisappearing();
    }

    private async Task LoadAsync()
    {
        if (read is not null) return;
        using var current = new CancellationTokenSource();
        read = current;
        refresh.IsEnabled = false;
        Ui.Announce(status, "Consultando el comprobante…");
        try
        {
            var receipt = await api.ReceiptAsync(payment.PagoId, current.Token);
            current.Token.ThrowIfCancellationRequested();
            if (receipt is null)
            {
                Ui.Announce(status, payment.Estado == "APROBADO"
                    ? "Pendiente de emisión por el prestador."
                    : "Todavía no hay un comprobante disponible para este pago.");
                return;
            }
            document = receipt;
            ShowDocument(receipt);
        }
        catch (Exception) when (current.IsCancellationRequested) { }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally
        {
            read = null;
            refresh.IsEnabled = true;
        }
    }

    private void ShowDocument(ReceiptItem receipt)
    {
        banner.Text = string.IsNullOrWhiteSpace(receipt.Aviso) ? SimulationNotice : receipt.Aviso;
        var type = receipt.TipoComprobante == "FACTURA" ? "Factura" : "Boleta";
        fields.Children.Clear();
        fields.Children.Add(Ui.Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Ui.Text($"{type} {receipt.Serie}-{receipt.Correlativo:D6}", 23, bold: true),
                Ui.Text($"{Ui.Day(receipt.FechaEmisionUtc)} · {Ui.Hour(receipt.FechaEmisionUtc)} (hora de Perú)", 15, Ui.Muted),
                Ui.Labeled("Emisor", Ui.Text($"{receipt.EmisorRazonSocial}\nRUC {receipt.EmisorRuc}")),
                Ui.Labeled("Receptor", Ui.Text($"{receipt.ReceptorNombre}\n{receipt.ReceptorTipoDocumento} {receipt.ReceptorNumeroDocumento}"))
            }
        }));
        Ui.Announce(status, null);
    }
}

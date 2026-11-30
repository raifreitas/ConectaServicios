namespace ConectaServicios.Cliente;

internal sealed partial class ComprobantePage : ContentPage
{
    internal const string SimulationNotice = "SIMULACIÓN LOCAL — SIN VALIDEZ TRIBUTARIA";

    private readonly ApiClient api;
    private readonly PaymentItem payment;
    private ReceiptItem? document;
    private CancellationTokenSource? read;

    internal ComprobantePage(ApiClient api, PaymentItem payment, string originTitle, ReceiptItem? document = null)
    {
        this.api = api;
        this.payment = payment;
        this.document = document;
        InitializeComponent();
        originLabel.Text = originTitle; paymentLabel.Text = $"Pago #{payment.PagoId} · {Ui.Price(payment.Monto)}";
        back.Clicked += async (_, _) => await Navigation.PopAsync();
        refresh.Clicked += async (_, _) => await LoadAsync();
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
        documentCard.IsVisible = true;
        documentTitle.Text = $"{type} {receipt.Serie}-{receipt.Correlativo:D6}";
        documentDate.Text = $"{Ui.Day(receipt.FechaEmisionUtc)} · {Ui.Hour(receipt.FechaEmisionUtc)} (hora de Perú)";
        issuer.Text = $"{receipt.EmisorRazonSocial}\nRUC {receipt.EmisorRuc}";
        recipient.Text = $"{receipt.ReceptorNombre}\n{receipt.ReceptorTipoDocumento} {receipt.ReceptorNumeroDocumento}";
        Ui.Announce(status, null);
    }
}

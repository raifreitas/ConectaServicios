namespace ConectaServicios.Cliente;

internal sealed partial class EmitirComprobantePage : ContentPage
{
    private static readonly string[] DocumentTypes = ["DNI", "RUC", "CE", "PASAPORTE"];
    private readonly EmitirComprobanteViewModel viewModel;
    private bool moving;

    internal EmitirComprobantePage(ApiClient api, PanelPayment entry)
    {
        viewModel = new EmitirComprobanteViewModel(api, entry.Payment.PagoId);
        InitializeComponent();
        originTitle.Text = $"{entry.Origin} · Pago #{entry.Payment.PagoId}"; amount.Text = Ui.Price(entry.Payment.Monto);
        receiptType.ItemsSource = new[] { "Boleta", "Factura" }; receiptType.SelectedIndex = 0;
        documentType.ItemsSource = DocumentTypes; documentType.SelectedIndex = 0;
        receiptType.SelectedIndexChanged += (_, _) => series.Text = receiptType.SelectedIndex == 1 ? "F001" : "B001";
        documentType.SelectedIndexChanged += (_, _) => UpdateHint();
        series.TextChanged += (_, _) => UpdateHint();
        number.TextChanged += (_, _) => UpdateHint();
        back.Clicked += async (_, _) => { if (!viewModel.IsBusy && !moving) await Navigation.PopAsync(); };
        submit.Clicked += async (_, _) =>
        {
            if (moving) return;
            var document = await viewModel.IssueAsync(ReadFields());
            if (document is null) return;
            moving = true;
            Render();
            try
            {
                await Navigation.PushAsync(new ComprobantePage(api, entry.Payment, entry.Origin, document));
                Navigation.RemovePage(this);
            }
            finally
            {
                moving = false;
                Render();
            }
        };
        viewModel.PropertyChanged += (_, _) => Render();
        UpdateHint();
        Render();
    }

    protected override bool OnBackButtonPressed() => viewModel.IsBusy || moving || base.OnBackButtonPressed();

    private ReceiptRequest ReadFields() => new(series.Text ?? "",
        documentType.SelectedItem as string ?? "", number.Text ?? "", name.Text ?? "");

    private void UpdateHint() => hint.Text = EmitirComprobanteViewModel.Hint(ReadFields());

    private void Render()
    {
        receiptType.IsEnabled = documentType.IsEnabled = series.IsEnabled = number.IsEnabled = name.IsEnabled = viewModel.CanEdit && !moving;
        submit.IsEnabled = back.IsEnabled = !viewModel.IsBusy && !moving;
        submit.Text = viewModel.ButtonText;
        Ui.Announce(status, viewModel.Notice);
    }
}

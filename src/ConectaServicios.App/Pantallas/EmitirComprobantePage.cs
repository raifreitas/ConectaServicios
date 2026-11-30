namespace ConectaServicios.Cliente;

internal sealed class EmitirComprobantePage : ContentPage
{
    private static readonly string[] DocumentTypes = ["DNI", "RUC", "CE", "PASAPORTE"];
    private readonly EmitirComprobanteViewModel viewModel;
    private readonly Picker receiptType = new() { Title = "Tipo de comprobante", ItemsSource = new[] { "Boleta", "Factura" }, SelectedIndex = 0 };
    private readonly Picker documentType = new() { Title = "Documento del receptor", ItemsSource = DocumentTypes, SelectedIndex = 0 };
    private readonly Entry series = Ui.Field("Serie");
    private readonly Entry number = Ui.Field("Número de documento");
    private readonly Entry name = Ui.Field("Nombre del receptor");
    private readonly Label hint = Ui.Text("", 14, Ui.Muted);
    private readonly Label status = Ui.Status();
    private readonly Button submit = Ui.Action("Emitir comprobante");
    private readonly Button back = Ui.Action("Volver", false);
    private bool moving;

    internal EmitirComprobantePage(ApiClient api, PanelPayment entry)
    {
        viewModel = new EmitirComprobanteViewModel(api, entry.Payment.PagoId);
        Title = "Emitir comprobante";
        BackgroundColor = Ui.Paper;
        NavigationPage.SetHasBackButton(this, false);
        series.Text = "B001";
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(new VerticalStackLayout
        {
            Padding = new Thickness(20, 10), BackgroundColor = Ui.Teal,
            Children = { Ui.Text(ComprobantePage.SimulationNotice, 17, Colors.White, true) }
        });
        layout.Add(new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 14), Spacing = 9, MaximumWidthRequest = 570,
                Children =
                {
                    Ui.Text($"{entry.Origin} · Pago #{entry.Payment.PagoId}", 20, bold: true),
                    Ui.Text(Ui.Price(entry.Payment.Monto), 19),
                    Ui.Labeled("Tipo de comprobante", receiptType),
                    Ui.Labeled("Serie", series),
                    Ui.Labeled("Tipo de documento del receptor", documentType),
                    Ui.Labeled("Número de documento", number),
                    Ui.Labeled("Nombre del receptor", name),
                    hint, status, submit, back
                }
            }
        }, 0, 1);
        Content = layout;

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

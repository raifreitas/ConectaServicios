namespace ConectaServicios.Cliente;

internal sealed partial class FormPage : ContentPage
{
    private readonly FormViewModel model;
    internal FormPage(FormViewModel model) { InitializeComponent(); this.model = model; Title = model.Title; BindingContext = model; }
    protected override bool OnBackButtonPressed() => !model.CanSave || base.OnBackButtonPressed();
    private async void SaveClicked(object sender, EventArgs e) { if (await model.SaveAsync()) await Navigation.PopAsync(); }
    private async void BackClicked(object sender, EventArgs e) { if (model.CanSave) await Navigation.PopAsync(); }
}

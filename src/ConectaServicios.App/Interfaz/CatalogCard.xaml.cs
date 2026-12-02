namespace ConectaServicios.Cliente;

internal sealed partial class CatalogCard : ContentView
{
    public CatalogCard() { InitializeComponent(); }
}

internal sealed record CatalogCardData(string Kind, string Symbol, string Category, string Title,
    string Subtitle, string Price, string Meta, CardAction Action)
{
    public ImageSource? Photo { get; init; }
    public string? Distance { get; init; }
    public bool HasDistance => Distance is not null;
    public bool IsService => Kind == "Servicio";
    public double PhotoHeight => IsService ? 112 : 154;
}

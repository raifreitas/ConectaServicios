using System.Globalization;
using Microsoft.Maui.Controls.Shapes;

namespace ConectaServicios.Cliente;

internal static class Ui
{
    private static bool Dark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color Theme(string light, string dark) => Color.FromArgb(Dark ? dark : light);
    internal static Color Ink => Theme("#352620", "#FFF8F1");
    internal static Color Teal => Theme("#C5482D", "#FFB29B");
    internal static Color Muted => Theme("#70584B", "#D9C5BA");
    internal static Color Paper => Theme("#FFF8F1", "#1B1716");
    internal static Color Surface => Theme("#FFFFFF", "#2A2423");
    internal static Color OnPrimary => Theme("#FFFFFF", "#2A1C1A");
    internal static Color Mint => Theme("#FFE4D4", "#3C2925");
    internal static Color Line => Theme("#EAD7C8", "#66514B");
    internal static Color Error => Theme("#B42332", "#FF8F97");
    internal static Color Success => Theme("#176B42", "#71D6A0");
    internal static Color Pending => Theme("#8A5700", "#F2C66D");

    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-PE");
    private static readonly TimeZoneInfo Lima = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
    internal static string Price(decimal value) => "S/ " + value.ToString("N2", Spanish);
    internal static string Distance(double value) => value < 1000 ? value.ToString("N0", Spanish) + " m"
        : (value / 1000).ToString("N1", Spanish) + " km";
    internal static string Day(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, Lima).ToString("dddd d 'de' MMMM 'de' yyyy", Spanish);
    internal static string Hour(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Lima).ToString("HH:mm", Spanish);
    internal static string BookingProgress(string state) => state switch
    {
        "PENDIENTE" => "Esperando confirmación del prestador",
        "CONFIRMADA" or "ATENDIDA" => "Lista para continuar",
        "RECHAZADA" => "Reserva rechazada",
        "CANCELADA" => "Reserva cancelada",
        _ => state
    };
    internal static string OrderProgress(string state) => state switch
    {
        "RESERVADA" or "ENTREGADA" => "Listo para continuar",
        "CANCELADA" => "Pedido cancelado",
        _ => state
    };

    internal static Label Text(string value, double size = 15, Color? color = null, bool bold = false) => new()
    {
        Text = value, TextColor = color ?? Ink, FontSize = size,
        FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
        LineBreakMode = LineBreakMode.WordWrap, VerticalOptions = LayoutOptions.Center
    };

    internal static Button Action(string value, bool primary = true) => new()
    {
        Text = value, FontSize = 15, FontAttributes = FontAttributes.Bold,
        CornerRadius = 9, Padding = new Thickness(17, 8), MinimumHeightRequest = 44,
        BackgroundColor = primary ? Teal : Surface,
        TextColor = primary ? OnPrimary : Teal,
        BorderColor = primary ? Teal : Line, BorderWidth = 1
    };

    internal static Border Card(View content) => new()
    {
        Stroke = Line, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 12 },
        BackgroundColor = Surface, Padding = new Thickness(19, 15), Content = content
    };

    internal static Label Status() => new() { FontSize = 15, TextColor = Muted, IsVisible = false };

    internal static void Announce(Label status, string? message, bool error = false)
    {
        status.Text = message;
        status.TextColor = error ? Error : Muted;
        status.IsVisible = !string.IsNullOrEmpty(message);
    }

    internal static Entry Field(string label, bool secret = false, Keyboard? keyboard = null)
    {
        var entry = new Entry { IsPassword = secret, Keyboard = keyboard ?? Keyboard.Default, MinimumHeightRequest = 44, TextColor = Ink,
            BackgroundColor = Surface, ClearButtonVisibility = secret ? ClearButtonVisibility.Never : ClearButtonVisibility.WhileEditing };
        SemanticProperties.SetDescription(entry, label);
        return entry;
    }

    internal static VerticalStackLayout Labeled(string label, View entry) => new()
    {
        Spacing = 3, Children = { Text(label, 14, bold: true), entry }
    };
}

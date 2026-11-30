using System.Globalization;
using Microsoft.Maui.Controls.Shapes;

namespace ConectaServicios.Cliente;

internal static class Ui
{
    internal static readonly Color Ink = Color.FromArgb("#173042");
    internal static readonly Color Teal = Color.FromArgb("#175A7A");
    internal static readonly Color Muted = Color.FromArgb("#526777");
    internal static readonly Color Paper = Color.FromArgb("#F6F8FA");
    internal static readonly Color Mint = Color.FromArgb("#E8F2F7");
    internal static readonly Color Line = Color.FromArgb("#D5E1E8");
    internal static readonly Color Error = Color.FromArgb("#943B28");
    internal static readonly Color Success = Color.FromArgb("#18794E");
    internal static readonly Color Pending = Color.FromArgb("#9A6700");

    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-PE");
    private static readonly TimeZoneInfo Lima = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
    internal static string Price(decimal value) => "S/ " + value.ToString("N2", Spanish);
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
        BackgroundColor = primary ? Teal : Colors.White,
        TextColor = primary ? Colors.White : Teal,
        BorderColor = primary ? Teal : Line, BorderWidth = 1
    };

    internal static Border Card(View content) => new()
    {
        Stroke = Line, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 12 },
        BackgroundColor = Colors.White, Padding = new Thickness(19, 15), Content = content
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
            BackgroundColor = Colors.White, ClearButtonVisibility = secret ? ClearButtonVisibility.Never : ClearButtonVisibility.WhileEditing };
        SemanticProperties.SetDescription(entry, label);
        return entry;
    }

    internal static VerticalStackLayout Labeled(string label, View entry) => new()
    {
        Spacing = 3, Children = { Text(label, 14, bold: true), entry }
    };
}

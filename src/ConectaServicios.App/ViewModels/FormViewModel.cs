using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

internal sealed record Choice(string Value, string Label) { public override string ToString() => Label; }
internal sealed class FormField : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Key { get; }
    public string Label { get; }
    public string Hint { get; }
    public string Kind { get; }
    public bool Required { get; }
    public bool IsText => Kind is "text" or "number" or "integer";
    public bool IsChoice => Kind == "choice";
    public bool IsBoolean => Kind == "bool";
    public bool IsDate => Kind == "date";
    public bool IsTime => Kind == "time";
    public Keyboard Keyboard => Kind is "number" or "integer" ? Keyboard.Numeric : Keyboard.Default;
    public string? Text { get; set; }
    public bool Checked { get; set; }
    public DateTime? Date { get; set; } = DateTime.Today;
    public TimeSpan? Time { get; set; } = new(9, 0, 0);
    private Choice? selected;
    public Choice? Selected { get => selected; set { if (selected == value) return; selected = value; PropertyChanged?.Invoke(this, new(nameof(Selected))); Changed?.Invoke(this); } }
    public Action<FormField>? Changed { get; set; }
    private Choice[] choices = [];
    public Choice[] Choices { get => choices; set { choices = value; PropertyChanged?.Invoke(this, new(nameof(Choices))); } }
    public bool NumericChoice { get; init; } = true;
    public FormField(string key, string label, string kind = "text", bool required = true, string hint = "", JsonNode? initial = null, Choice[]? options = null)
    {
        Key = key; Label = label; Kind = kind; Required = required; Hint = hint;
        Choices = options ?? []; Text = initial?.ToString(); Checked = initial?.ToString().Equals("true", StringComparison.OrdinalIgnoreCase) == true;
        if (DateTime.TryParse(Text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) Date = date;
        if (TimeSpan.TryParse(Text, CultureInfo.InvariantCulture, out var time)) Time = time;
        selected = Choices.FirstOrDefault(c => c.Value == Text);
    }
    internal JsonNode? Read()
    {
        string? value = IsChoice ? Selected?.Value : Text?.Trim();
        if (IsBoolean) return JsonValue.Create(Checked);
        if (IsDate) return JsonValue.Create(Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (IsTime) return JsonValue.Create(Time?.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture));
        if (string.IsNullOrWhiteSpace(value))
        {
            if (Required) throw new InvalidOperationException($"Completa {Label.ToLowerInvariant()}.");
            return null;
        }
        if (Kind == "integer" || IsChoice && NumericChoice)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) throw new InvalidOperationException($"Revisa {Label.ToLowerInvariant()}.");
            return JsonValue.Create(number);
        }
        if (Kind == "number")
        {
            if (!decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)) throw new InvalidOperationException($"Revisa {Label.ToLowerInvariant()}.");
            return JsonValue.Create(number);
        }
        return JsonValue.Create(value);
    }
}

internal sealed class FormViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title { get; }
    public string Description { get; }
    public FormField[] Fields { get; }
    public string SaveText { get; }
    public bool CanSave => !busy;
    public string? Status { get; private set; }
    private bool busy;
    private readonly Func<JsonObject, Task> save;
    public FormViewModel(string title, string description, FormField[] fields, Func<JsonObject, Task> save, string saveText = "Guardar")
    { Title = title; Description = description; Fields = fields; this.save = save; SaveText = saveText; }
    public async Task<bool> SaveAsync()
    {
        if (busy) return false; busy = true; Status = "Guardando…"; Notify();
        try
        {
            var body = new JsonObject();
            foreach (var field in Fields) body[field.Key] = field.Read();
            await save(body); return true;
        }
        catch (Exception ex) { Status = ex.Message; return false; }
        finally { busy = false; Notify(); }
    }
    private void Notify() => PropertyChanged?.Invoke(this, new(string.Empty));
}

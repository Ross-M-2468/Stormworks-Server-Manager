using CommunityToolkit.Mvvm.ComponentModel;

namespace StormworksServerManager.App.ViewModels;

/// <summary>
/// One generic server_config.xml attribute, editable as a checkbox (true/false values) or a
/// text field (everything else) without the app needing a hand-declared property for it.
/// </summary>
public sealed partial class AttributeEditRow : ObservableObject
{
    public string Name { get; }
    public bool IsBool { get; }

    [ObservableProperty] private string textValue;
    [ObservableProperty] private bool boolValue;

    public AttributeEditRow(string name, string value)
    {
        Name = name;
        IsBool = bool.TryParse(value, out var b);
        boolValue = IsBool && b;
        textValue = value;
    }

    /// <summary>A human-friendly label derived from the attribute name, e.g. "third_person_vehicle" -> "Third Person Vehicle".</summary>
    public string Label
    {
        get
        {
            var words = Name.Split('_', StringSplitOptions.RemoveEmptyEntries);
            return string.Join(' ', words.Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
        }
    }

    public string CurrentValue => IsBool ? (BoolValue ? "true" : "false") : TextValue;
}

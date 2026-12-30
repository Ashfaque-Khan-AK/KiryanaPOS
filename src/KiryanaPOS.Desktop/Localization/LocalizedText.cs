using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace KiryanaPOS.Desktop.Localization;

/// <summary>
/// A text control whose content is looked up from the embedded localization catalogs by key.
/// It refreshes automatically when the operator switches language.
/// </summary>
public sealed class LocalizedText : TextBlock
{
    public static readonly StyledProperty<string?> KeyProperty =
        AvaloniaProperty.Register<LocalizedText, string?>(nameof(Key));

    public LocalizedText()
    {
        UpdateText();
    }

    public string? Key
    {
        get => GetValue(KeyProperty);
        set => SetValue(KeyProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KeyProperty)
        {
            UpdateText();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
        UpdateText();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LocalizationManager.Instance.LanguageChanged -= OnLanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => UpdateText();

    private void UpdateText()
    {
        var key = Key;
        Text = string.IsNullOrWhiteSpace(key) ? string.Empty : LocalizationManager.Instance.Get(key);
    }
}

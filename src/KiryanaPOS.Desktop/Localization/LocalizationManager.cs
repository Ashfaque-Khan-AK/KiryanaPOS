using Avalonia.Media;
using KiryanaPOS.Contracts.System;

namespace KiryanaPOS.Desktop.Localization;

/// <summary>
/// Application-wide localization state. Views subscribe through LocalizedText or explicit
/// LanguageChanged handlers so every screen updates text and flow direction immediately.
/// </summary>
public sealed class LocalizationManager
{
    private static readonly FontFamily UrduFontFamily = new(
        "avares://KiryanaPOS.Desktop/Assets/Fonts/NotoNastaliqUrdu-Variable.ttf#Noto Nastaliq Urdu");

    private static readonly FontFamily SindhiFontFamily = new(
        "avares://KiryanaPOS.Desktop/Assets/Fonts/NotoNaskhArabic-Variable.ttf#Noto Naskh Arabic");

    private readonly LocalizationService _service = new();

    private LocalizationManager()
    {
        CurrentLanguage = _service.Languages[0];
    }

    public static LocalizationManager Instance { get; } = new();

    public IReadOnlyList<LanguageOption> Languages => _service.Languages;

    public LanguageOption CurrentLanguage { get; private set; }

    public string LanguageCode => CurrentLanguage.Code;

    public bool IsRightToLeft => CurrentLanguage.IsRightToLeft;

    public FlowDirection FlowDirection => IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public FontFamily CurrentFontFamily => LanguageCode switch
    {
        "ur" => UrduFontFamily,
        "sd" => SindhiFontFamily,
        _ => FontFamily.Default
    };

    public event EventHandler? LanguageChanged;

    public void ApplyOverrides(IEnumerable<LocalizedResourceDto> resources)
    {
        _service.SetOverrides(resources);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetLanguage(string code)
    {
        var language = _service.Languages.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
        if (language is null || string.Equals(language.Code, CurrentLanguage.Code, StringComparison.Ordinal))
        {
            return;
        }

        CurrentLanguage = language;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string Get(string key) => _service.Get(CurrentLanguage.Code, key);

    public string Format(string key, params object?[] arguments) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, Get(key), arguments);

    public bool HasKey(string key) => _service.TryGet(CurrentLanguage.Code, key, out _);

    public string GetOrRaw(string key, string raw) => _service.TryGet(CurrentLanguage.Code, key, out var value) ? value : raw;

    public string GetError(string? code, string? fallbackDetail = null)
    {
        if (!string.IsNullOrWhiteSpace(code) && _service.TryGet(CurrentLanguage.Code, "Error." + code, out var localized))
        {
            return localized;
        }

        if (!string.IsNullOrWhiteSpace(fallbackDetail))
        {
            return fallbackDetail;
        }

        return Get("Error.Generic");
    }
}

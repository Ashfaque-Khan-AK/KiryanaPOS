using System.Reflection;
using System.Text.Json;

namespace KiryanaPOS.Desktop.Localization;

public sealed record LanguageOption(string Code, string NativeName, bool IsRightToLeft);

/// <summary>
/// Loads user-facing text from embedded JSON catalogs. XAML contains no literal UI strings;
/// every visible label is resolved for the selected language. Adding a language requires adding
/// a catalog file and a LanguageOption entry, not editing views.
/// </summary>
public sealed class LocalizationService
{
    private const string DefaultLanguage = "en";
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _catalogs = new(StringComparer.Ordinal);

    public LocalizationService()
    {
        Languages =
        [
            new LanguageOption("en", "English", IsRightToLeft: false),
            new LanguageOption("ur", "اردو", IsRightToLeft: true),
            new LanguageOption("sd", "سنڌي", IsRightToLeft: true)
        ];

        var assembly = typeof(LocalizationService).Assembly;
        foreach (var language in Languages)
        {
            var resourceName = $"KiryanaPOS.Desktop.Localization.{language.Code}.json";
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded localization catalog '{resourceName}' was not found.");
            using var document = JsonDocument.Parse(stream);
            _catalogs[language.Code] = document.RootElement
                .EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
        }
    }

    public IReadOnlyList<LanguageOption> Languages { get; }

    public string Get(string languageCode, string key)
    {
        if (TryGet(languageCode, key, out var value))
        {
            return value;
        }

        throw new KeyNotFoundException($"Localization key '{key}' is missing for language '{languageCode}'.");
    }

    public bool TryGet(string languageCode, string key, out string value)
    {
        if (_catalogs.TryGetValue(languageCode, out var catalog) && catalog.TryGetValue(key, out var localized))
        {
            value = localized;
            return true;
        }

        if (_catalogs.TryGetValue(DefaultLanguage, out var fallback) && fallback.TryGetValue(key, out var fallbackValue))
        {
            value = fallbackValue;
            return true;
        }

        value = string.Empty;
        return false;
    }
}

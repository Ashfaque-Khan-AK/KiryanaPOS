using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using KiryanaPOS.Desktop.Localization;

namespace KiryanaPOS.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly LocalizationService _localization;

    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    [ObservableProperty]
    private string _appTitle = string.Empty;

    [ObservableProperty]
    private string _welcomeTitle = string.Empty;

    [ObservableProperty]
    private string _welcomeBody = string.Empty;

    [ObservableProperty]
    private string _languageLabel = string.Empty;

    [ObservableProperty]
    private string _milestoneBadge = string.Empty;

    [ObservableProperty]
    private string _localOnlyNote = string.Empty;

    [ObservableProperty]
    private FlowDirection _flowDirection = FlowDirection.LeftToRight;

    public MainWindowViewModel()
        : this(new LocalizationService())
    {
    }

    public MainWindowViewModel(LocalizationService localization)
    {
        _localization = localization;
        Languages = new ObservableCollection<LanguageOption>(localization.Languages);
        _selectedLanguage = Languages[0];
        ApplyLanguage(_selectedLanguage);
    }

    public ObservableCollection<LanguageOption> Languages { get; }

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (value is not null)
        {
            ApplyLanguage(value);
        }
    }

    private void ApplyLanguage(LanguageOption language)
    {
        FlowDirection = language.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        AppTitle = _localization.Get(language.Code, "AppTitle");
        WelcomeTitle = _localization.Get(language.Code, "WelcomeTitle");
        WelcomeBody = _localization.Get(language.Code, "WelcomeBody");
        LanguageLabel = _localization.Get(language.Code, "LanguageLabel");
        MilestoneBadge = _localization.Get(language.Code, "MilestoneBadge");
        LocalOnlyNote = _localization.Get(language.Code, "LocalOnlyNote");
    }
}

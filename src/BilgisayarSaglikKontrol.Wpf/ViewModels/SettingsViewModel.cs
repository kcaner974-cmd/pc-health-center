using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly IUserPreferencesService _preferencesService;
    private readonly Action<string> _applyCulture;
    private LanguageOption _selectedLanguage;
    private readonly RelayCommand _selectTurkishCommand;
    private readonly RelayCommand _selectEnglishCommand;

    public SettingsViewModel(
        IUserPreferencesService preferencesService,
        Action<string> applyCulture)
    {
        _preferencesService = preferencesService;
        _applyCulture = applyCulture;
        Languages =
        [
            new LanguageOption("tr-TR", "Türkçe"),
            new LanguageOption("en-US", "English")
        ];
        _selectedLanguage = Languages.First(option => option.Code == _preferencesService.LanguageCode);
        _selectTurkishCommand = new RelayCommand(_ => SelectLanguage("tr-TR"));
        _selectEnglishCommand = new RelayCommand(_ => SelectLanguage("en-US"));
    }

    public IReadOnlyList<LanguageOption> Languages { get; }

    public LanguageOption SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (!SetProperty(ref _selectedLanguage, value))
            {
                return;
            }

            _preferencesService.SetLanguageCode(value.Code);
            _applyCulture(value.Code);
            RaisePropertyChanged(nameof(IsTurkishSelected));
            RaisePropertyChanged(nameof(IsEnglishSelected));
        }
    }

    public bool IsTurkishSelected => SelectedLanguage.Code == "tr-TR";
    public bool IsEnglishSelected => SelectedLanguage.Code == "en-US";
    public System.Windows.Input.ICommand SelectTurkishCommand => _selectTurkishCommand;
    public System.Windows.Input.ICommand SelectEnglishCommand => _selectEnglishCommand;

    private void SelectLanguage(string code) =>
        SelectedLanguage = Languages.First(option => option.Code == code);
}

public sealed record LanguageOption(string Code, string DisplayName);

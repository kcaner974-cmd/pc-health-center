using System.Text.Json;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IUserPreferencesService
{
    string LanguageCode { get; }

    void SetLanguageCode(string languageCode);
}

public sealed class UserPreferencesService : IUserPreferencesService
{
    private const string DefaultLanguageCode = "tr-TR";
    private readonly string _settingsPath;
    private UserPreferences _preferences;

    public UserPreferencesService()
    {
        string settingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BilgisayarSaglikKontrolMerkezi");
        _settingsPath = Path.Combine(settingsDirectory, "preferences.json");
        _preferences = Load();
    }

    public string LanguageCode => _preferences.LanguageCode;

    public void SetLanguageCode(string languageCode)
    {
        string normalizedCode = languageCode.Equals("en-US", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : DefaultLanguageCode;

        if (string.Equals(_preferences.LanguageCode, normalizedCode, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _preferences = new UserPreferences(normalizedCode);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_preferences));
        }
        catch (IOException)
        {
            // A preference write failure must not interrupt the running application.
        }
        catch (UnauthorizedAccessException)
        {
            // The default Turkish preference remains active if the local profile is unavailable.
        }
    }

    private UserPreferences Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new UserPreferences(DefaultLanguageCode);
            }

            UserPreferences? preferences = JsonSerializer.Deserialize<UserPreferences>(File.ReadAllText(_settingsPath));
            return preferences is { LanguageCode: "en-US" or "tr-TR" }
                ? preferences
                : new UserPreferences(DefaultLanguageCode);
        }
        catch (IOException)
        {
            return new UserPreferences(DefaultLanguageCode);
        }
        catch (JsonException)
        {
            return new UserPreferences(DefaultLanguageCode);
        }
        catch (UnauthorizedAccessException)
        {
            return new UserPreferences(DefaultLanguageCode);
        }
    }

    private sealed record UserPreferences(string LanguageCode);
}

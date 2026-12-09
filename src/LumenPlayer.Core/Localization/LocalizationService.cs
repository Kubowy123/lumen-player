using System.ComponentModel;
using System.Globalization;

namespace LumenPlayer.Core.Localization;

/// <summary>Język interfejsu wybrany przez użytkownika.</summary>
public enum AppLanguage
{
    System,
    Polish,
    English
}

/// <summary>
/// Pojedynczy tekst interfejsu. Wartość jest aktualizowana przy zmianie języka,
/// dzięki czemu powiązania WPF odświeżają się bez ponownego uruchamiania aplikacji.
/// </summary>
public sealed class TranslationEntry : INotifyPropertyChanged
{
    private string _value;

    internal TranslationEntry(string key, string value)
    {
        Key = key;
        _value = value;
    }

    public string Key { get; }

    public string Value
    {
        get => _value;
        internal set
        {
            if (string.Equals(_value, value, StringComparison.Ordinal))
            {
                return;
            }

            _value = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Proste, wbudowane tłumaczenia interfejsu. Kluczem jest tekst polski, więc
/// kod źródłowy pozostaje czytelny, a brak tłumaczenia bezpiecznie wraca do polskiego.
/// </summary>
public sealed class LocalizationService
{
    private readonly Dictionary<string, TranslationEntry> _entries = new(StringComparer.Ordinal);
    private AppLanguage _selectedLanguage = AppLanguage.System;
    private string _effectiveLanguage = "pl";

    private LocalizationService()
    {
    }

    public static LocalizationService Instance { get; } = new();

    public event EventHandler? LanguageChanged;

    public AppLanguage SelectedLanguage => _selectedLanguage;

    /// <summary>Aktywny język po rozwiązaniu opcji „systemowy”: pl albo en.</summary>
    public string EffectiveLanguage => _effectiveLanguage;

    public bool IsEnglish => string.Equals(_effectiveLanguage, "en", StringComparison.Ordinal);

    public void Initialize(AppLanguage language)
    {
        _selectedLanguage = language;
        ApplyLanguage();
    }

    public void SetLanguage(AppLanguage language)
    {
        if (_selectedLanguage == language)
        {
            return;
        }

        _selectedLanguage = language;
        ApplyLanguage();
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Tłumaczy pojedynczy tekst. Nieznane teksty pozostają po polsku.</summary>
    public string T(string polish)
    {
        if (!IsEnglish)
        {
            return polish;
        }

        return EnglishStrings.Translations.TryGetValue(polish, out var english) ? english : polish;
    }

    /// <summary>Tłumaczy szablon i podstawia argumenty (format string).</summary>
    public string F(string polish, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, T(polish), args);

    /// <summary>Zwraca stabilny obiekt dla powiązań XAML (markup extension).</summary>
    public TranslationEntry GetEntry(string polish)
    {
        if (_entries.TryGetValue(polish, out var existing))
        {
            return existing;
        }

        var entry = new TranslationEntry(polish, T(polish));
        _entries[polish] = entry;
        return entry;
    }

    public static AppLanguage Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "pl" or "polish" or "polski" => AppLanguage.Polish,
        "en" or "english" or "angielski" => AppLanguage.English,
        _ => AppLanguage.System
    };

    public static string ToStorage(AppLanguage language) => language switch
    {
        AppLanguage.Polish => "pl",
        AppLanguage.English => "en",
        _ => "system"
    };

    private void ApplyLanguage()
    {
        _effectiveLanguage = _selectedLanguage switch
        {
            AppLanguage.Polish => "pl",
            AppLanguage.English => "en",
            _ => ResolveSystemLanguage()
        };

        foreach (var entry in _entries.Values)
        {
            entry.Value = T(entry.Key);
        }
    }

    private static string ResolveSystemLanguage()
    {
        var culture = CultureInfo.CurrentUICulture;
        if (string.IsNullOrWhiteSpace(culture.Name))
        {
            culture = CultureInfo.CurrentCulture;
        }

        return string.Equals(culture.TwoLetterISOLanguageName, "pl", StringComparison.OrdinalIgnoreCase)
            ? "pl"
            : "en";
    }
}

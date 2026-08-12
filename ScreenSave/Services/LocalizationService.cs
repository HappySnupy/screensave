namespace ScreenSave.Services;

public class LocalizationService
{
    public const string English = "en-US";
    public const string Korean = "ko-KR";

    public void Apply(string? language)
    {
        var culture = language == Korean ? Korean : English;
        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;
        var existing = dictionaries.FirstOrDefault(dictionary => dictionary.Source?.OriginalString.Contains("Resources/Strings.") == true);
        if (existing is not null) dictionaries.Remove(existing);
        dictionaries.Add(new System.Windows.ResourceDictionary { Source = new Uri($"Resources/Strings.{culture}.xaml", UriKind.Relative) });
    }
}

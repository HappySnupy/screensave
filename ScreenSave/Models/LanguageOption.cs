namespace ScreenSave.Models;

public sealed class LanguageOption(string code, string displayName)
{
    public string Code { get; } = code;
    public string DisplayName { get; } = displayName;
}

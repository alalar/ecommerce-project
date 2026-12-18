namespace Api.Services;

public sealed class LocalizationOptions
{
    public const string SectionName = "Localization";

    public string DefaultLanguage { get; set; } = string.Empty;
}

public sealed class StoreOptions
{
    public const string SectionName = "Store";

    public string Currency { get; set; } = string.Empty;
}

public sealed class AuthCookieOptions
{
    public const string SectionName = "Jwt";

    public string CookieName { get; set; } = string.Empty;
}

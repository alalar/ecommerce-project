using System.ComponentModel.DataAnnotations;
using Api.Constants;

namespace Api.DTOs;

public sealed class CustomerRegistrationRequestDto
{
    private string email = string.Empty;

    [Required, EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string Email
    {
        get => email;
        set => email = value?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [Required, StringLength(FieldLengths.Authentication.PasswordInput, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public FiscalContactDto FiscalInfo { get; set; } = new();

    [RegularExpression("^(es|en)$")]
    public string? PreferredLanguage { get; set; }
}

public sealed class CustomerLoginRequestDto
{
    private string email = string.Empty;

    [Required, EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string Email
    {
        get => email;
        set => email = value?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [Required, StringLength(FieldLengths.Authentication.PasswordInput)]
    public string Password { get; set; } = string.Empty;
}

public sealed class AdminLoginRequestDto
{
    private string email = string.Empty;

    [Required, EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string Email
    {
        get => email;
        set => email = value?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [Required, StringLength(FieldLengths.Authentication.PasswordInput)]
    public string Password { get; set; } = string.Empty;
}

public sealed record AuthTokenDto(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAtUtc,
    AuthenticatedUserDto User);

public sealed record AuthenticatedUserDto(
    int Id,
    string Email,
    string Role,
    string? FullName);

/// <summary>Contains the request token used to protect cookie-authenticated mutations.</summary>
public sealed record CsrfTokenDto(string RequestToken);

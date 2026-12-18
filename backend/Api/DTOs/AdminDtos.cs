using System.ComponentModel.DataAnnotations;
using Api.Constants;

namespace Api.DTOs;

public sealed class CreateAdminUserRequestDto
{
    private string email = string.Empty;

    [Required, EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string Email
    {
        get => email;
        set => email = value?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [Required, StringLength(FieldLengths.Authentication.PasswordInput, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Admin.FullName)]
    public string FullName { get; set; } = string.Empty;

    [Required, RegularExpression("^(SuperAdmin|Admin)$")]
    public string Role { get; set; } = "Admin";
}

public sealed class UpdateAdminUserRequestDto
{
    private string email = string.Empty;

    [Required, EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string Email
    {
        get => email;
        set => email = value?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [Required, StringLength(FieldLengths.Admin.FullName)]
    public string FullName { get; set; } = string.Empty;

    [Required, RegularExpression("^(SuperAdmin|Admin)$")]
    public string Role { get; set; } = "Admin";

    public bool IsActive { get; set; } = true;
}

public sealed class ResetAdminPasswordRequestDto
{
    [Required, StringLength(FieldLengths.Authentication.PasswordInput, MinimumLength = 12)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed record AdminUserDto(
    int Id,
    string Email,
    string FullName,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastLoginAtUtc);

public sealed class AdminUserSearchRequestDto
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 25;

    public string? Search { get; set; }
    public string? Role { get; set; }
    public bool? IsActive { get; set; }
}

public sealed class PaymentLogSearchRequestDto
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 25;

    public string? OrderNumber { get; set; }

    [RegularExpression("^(REDSYS|PAYPAL)$")]
    public string? PaymentGateway { get; set; }

    public DateTimeOffset? FromUtc { get; set; }
    public DateTimeOffset? ToUtc { get; set; }
}

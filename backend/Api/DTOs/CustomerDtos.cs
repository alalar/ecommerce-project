using System.ComponentModel.DataAnnotations;
using Api.Constants;

namespace Api.DTOs;

public sealed class UpdateCustomerProfileRequestDto
{
    [Required]
    public FiscalContactDto FiscalInfo { get; set; } = new();

    [Required, RegularExpression("^(es|en)$")]
    public string PreferredLanguage { get; set; } = "es";
}

public class CreateCustomerAddressRequestDto
{
    [Required, StringLength(FieldLengths.Customer.AddressAlias, MinimumLength = 1)]
    public string Alias { get; set; } = string.Empty;

    [Required]
    public AddressDto Address { get; set; } = new();

    public bool IsDefaultDelivery { get; set; }
    public bool IsDefaultInvoice { get; set; }
}

public sealed class UpdateCustomerAddressRequestDto : CreateCustomerAddressRequestDto
{
}

public sealed record CustomerProfileDto(
    int Id,
    string Email,
    FiscalContactDto FiscalInfo,
    string PreferredLanguage,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<CustomerAddressDto> Addresses);

public sealed record CustomerAddressDto(
    int Id,
    string Alias,
    AddressDto Address,
    bool IsDefaultDelivery,
    bool IsDefaultInvoice);

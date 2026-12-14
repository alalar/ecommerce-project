using System.ComponentModel.DataAnnotations;
using Api.Constants;

namespace Api.DTOs;

public sealed class ShippingZoneTranslationInputDto
{
    [Required, RegularExpression("^[a-z]{2}(?:-[A-Z]{2})?$"), StringLength(FieldLengths.Translation.LanguageCode)]
    public string LanguageCode { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Shipping.Name)]
    public string Name { get; set; } = string.Empty;

    [StringLength(FieldLengths.Shipping.EstimatedDeliveryText)]
    public string? EstimatedDeliveryText { get; set; }
}

public sealed class ShippingRateInputDto
{
    [Range(typeof(decimal), "0", "9999999.999")]
    public decimal MinWeightKg { get; set; }

    [Range(typeof(decimal), "0.001", "9999999.999")]
    public decimal MaxWeightKg { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal Price { get; set; }

    [Range(1, int.MaxValue)]
    public int VatRateId { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class ShippingZoneUpsertRequestDto : IValidatableObject
{
    [Required, StringLength(FieldLengths.Shipping.ZoneCode), RegularExpression("^[A-Z0-9_-]+$")]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Shipping.CountryCodes)]
    [RegularExpression("^[A-Z]{2}(?:,[A-Z]{2})*$")]
    public string CountryCodes { get; set; } = string.Empty;

    [StringLength(FieldLengths.Shipping.PostalCodePrefixes)]
    public string? PostalCodePrefixes { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? FreeShippingThreshold { get; set; }

    public bool IsActive { get; set; } = true;

    [Required, MinLength(1)]
    public List<ShippingZoneTranslationInputDto> Translations { get; set; } = [];

    [Required]
    public List<ShippingRateInputDto> Rates { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        for (var index = 0; index < Rates.Count; index++)
        {
            if (Rates[index].MaxWeightKg <= Rates[index].MinWeightKg)
            {
                yield return new ValidationResult(
                    "MaxWeightKg must be greater than MinWeightKg.",
                    [$"{nameof(Rates)}[{index}].{nameof(ShippingRateInputDto.MaxWeightKg)}"]);
            }
        }
    }
}

public sealed record ShippingZoneDto(
    int Id,
    string Code,
    string CountryCodes,
    string? PostalCodePrefixes,
    decimal? FreeShippingThreshold,
    bool IsActive,
    IReadOnlyList<ShippingZoneTranslationDto> Translations,
    IReadOnlyList<ShippingRateDto> Rates);

public sealed record ShippingZoneTranslationDto(
    int Id,
    string LanguageCode,
    string Name,
    string? EstimatedDeliveryText);

public sealed record ShippingRateDto(
    int Id,
    decimal MinWeightKg,
    decimal MaxWeightKg,
    decimal Price,
    int VatRateId,
    bool IsActive);

public sealed class ShippingQuoteRequestDto
{
    [Required]
    public AddressDto DeliveryAddress { get; set; } = new();

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal ItemsTotal { get; set; }

    [Range(typeof(decimal), "0", "9999999.999")]
    public decimal TotalWeightKg { get; set; }
}

public sealed record ShippingQuoteDto(
    int ShippingZoneId,
    string ZoneCode,
    string ZoneName,
    decimal ShippingNet,
    decimal ShippingTax,
    decimal ShippingTotal,
    bool IsFreeShipping,
    string? EstimatedDeliveryText);

using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Api.Constants;

namespace Api.DTOs;

public sealed class FiscalContactDto : IValidatableObject
{
    private string? vatNumber;
    private string email = string.Empty;
    private string? email2;
    private string? phone;
    private string? phone2;

    [Required, StringLength(FieldLengths.Contact.FullNameOrCompany)]
    public string FullNameOrCompany { get; set; } = string.Empty;

    [StringLength(FieldLengths.Contact.PersonName)]
    public string? FirstName { get; set; }

    [StringLength(FieldLengths.Contact.PersonName)]
    public string? LastName { get; set; }

    [StringLength(FieldLengths.Contact.VatNumber)]
    public string? VatNumber
    {
        get => vatNumber;
        set => vatNumber = DtoNormalization.CompactUppercase(value);
    }

    [Required, EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string Email
    {
        get => email;
        set => email = value?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    [EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string? Email2
    {
        get => email2;
        set => email2 = DtoNormalization.NormalizeEmail(value);
    }

    [StringLength(FieldLengths.Contact.Phone)]
    public string? Phone
    {
        get => phone;
        set => phone = DtoNormalization.NormalizePhone(value);
    }

    [StringLength(FieldLengths.Contact.Phone)]
    public string? Phone2
    {
        get => phone2;
        set => phone2 = DtoNormalization.NormalizePhone(value);
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Phone) && !DtoValidation.IsValidPhone(Phone))
            yield return new ValidationResult("Phone must use a valid international format.", [nameof(Phone)]);

        if (!string.IsNullOrWhiteSpace(Phone2) && !DtoValidation.IsValidPhone(Phone2))
            yield return new ValidationResult("Phone2 must use a valid international format.", [nameof(Phone2)]);
    }

    public IEnumerable<ValidationResult> ValidateForCountry(string countryCode)
    {
        if (string.IsNullOrWhiteSpace(VatNumber))
            yield break;

        if (!DtoValidation.IsValidVatNumber(VatNumber, countryCode))
            yield return new ValidationResult("VatNumber is not valid for the specified country.", [nameof(VatNumber)]);
    }
}

public sealed class AddressDto : IValidatableObject
{
    private string postalCode = string.Empty;
    private string countryCode = "ES";

    [Required, StringLength(FieldLengths.Address.Street)]
    public string Street { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Address.City)]
    public string City { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Address.PostalCode)]
    public string PostalCode
    {
        get => postalCode;
        set => postalCode = value?.Trim().ToUpperInvariant() ?? string.Empty;
    }

    [Required, StringLength(FieldLengths.Address.Province)]
    public string Province { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Address.CountryCode), RegularExpression("^[A-Z]{2}$")]
    public string CountryCode
    {
        get => countryCode;
        set => countryCode = value?.Trim().ToUpperInvariant() ?? string.Empty;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!DtoValidation.IsValidPostalCode(PostalCode, CountryCode))
            yield return new ValidationResult("PostalCode is not valid for the specified country.", [nameof(PostalCode)]);
    }
}

internal static class DtoValidation
{
    private const string SpanishDniLetters = "TRWAGMYFPDXBNJZSQVHLCKE";
    private const string SpanishCifControlLetters = "JABCDEFGHI";

    public static bool IsValidPhone(string phone) =>
        phone.StartsWith("+34", StringComparison.Ordinal)
            ? Regex.IsMatch(phone, @"^\+34[6789]\d{8}$", RegexOptions.CultureInvariant)
            : Regex.IsMatch(phone, @"^\+[1-9]\d{7,14}$", RegexOptions.CultureInvariant);

    public static bool IsValidPostalCode(string postalCode, string countryCode) =>
        countryCode == "ES"
            ? Regex.IsMatch(postalCode, @"^(?:0[1-9]|[1-4]\d|5[0-2])\d{3}$", RegexOptions.CultureInvariant)
            : Regex.IsMatch(postalCode, @"^[A-Z0-9\s-]{3,10}$", RegexOptions.CultureInvariant);

    public static bool IsValidVatNumber(string vatNumber, string countryCode)
    {
        if (countryCode != "ES")
            return Regex.IsMatch(vatNumber, @"^[A-Z]{2}[A-Z0-9]{2,13}$", RegexOptions.CultureInvariant);

        return IsValidSpanishDni(vatNumber) || IsValidSpanishNie(vatNumber) || IsValidSpanishCif(vatNumber);
    }

    private static bool IsValidSpanishDni(string value)
    {
        if (!Regex.IsMatch(value, @"^\d{8}[A-Z]$", RegexOptions.CultureInvariant))
            return false;

        var number = int.Parse(value.AsSpan(0, 8), System.Globalization.CultureInfo.InvariantCulture);
        return value[8] == SpanishDniLetters[number % SpanishDniLetters.Length];
    }

    private static bool IsValidSpanishNie(string value)
    {
        if (!Regex.IsMatch(value, @"^[XYZ]\d{7}[A-Z]$", RegexOptions.CultureInvariant))
            return false;

        var prefix = value[0] switch { 'X' => '0', 'Y' => '1', _ => '2' };
        var number = int.Parse(string.Concat(prefix, value.Substring(1, 7)), System.Globalization.CultureInfo.InvariantCulture);
        return value[8] == SpanishDniLetters[number % SpanishDniLetters.Length];
    }

    private static bool IsValidSpanishCif(string value)
    {
        if (!Regex.IsMatch(value, @"^[ABCDEFGHJNPQRSUVW]\d{7}[A-Z0-9]$", RegexOptions.CultureInvariant))
            return false;

        var sum = 0;
        for (var index = 0; index < 7; index++)
        {
            var digit = value[index + 1] - '0';
            if (index % 2 == 0)
            {
                var doubled = digit * 2;
                sum += doubled / 10 + doubled % 10;
            }
            else
            {
                sum += digit;
            }
        }

        var controlDigit = (10 - sum % 10) % 10;
        var controlLetter = SpanishCifControlLetters[controlDigit];
        var cifType = value[0];
        var requiresDigit = cifType is 'A' or 'B' or 'E' or 'H';
        var requiresLetter = cifType is 'P' or 'Q' or 'S' or 'N' or 'W';

        return value[8] switch
        {
            >= '0' and <= '9' => !requiresLetter && value[8] - '0' == controlDigit,
            >= 'A' and <= 'Z' => !requiresDigit && value[8] == controlLetter,
            _ => false
        };
    }
}

internal static class DtoNormalization
{
    public static string? NormalizeEmail(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    public static string? NormalizePhone(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : new string(value
                .Where(character => !char.IsWhiteSpace(character) && character is not '(' and not ')' and not '-')
                .ToArray());

    public static string? CompactUppercase(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : string.Concat(value.Where(character => !char.IsWhiteSpace(character) && character != '-'))
                .ToUpperInvariant();

    public static string NormalizeSlug(string? value) => value?.Trim().ToLowerInvariant() ?? string.Empty;

    public static string NormalizeSku(string? value) => value?.Trim().ToUpperInvariant() ?? string.Empty;
}

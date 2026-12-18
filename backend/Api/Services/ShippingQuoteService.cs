using System.Text.RegularExpressions;
using Api.Data;
using Api.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Services;

public enum ShippingQuoteFailure
{
    InvalidAddress,
    NoApplicableZone,
    NoApplicableRate,
    AmbiguousZone,
    InvalidZoneConfiguration
}

public sealed class ShippingQuoteException(ShippingQuoteFailure failure, string message) : Exception(message)
{
    public ShippingQuoteFailure Failure { get; } = failure;
}

public interface IShippingQuoteService
{
    Task<ShippingQuoteDto> GetQuoteAsync(
        AddressDto address,
        decimal itemsTotal,
        decimal totalWeightKg,
        string languageCode,
        CancellationToken cancellationToken);
}

public sealed class ShippingQuoteService(
    AppDbContext context,
    IOptions<LocalizationOptions> localizationOptions) : IShippingQuoteService
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    public async Task<ShippingQuoteDto> GetQuoteAsync(
        AddressDto address,
        decimal itemsTotal,
        decimal totalWeightKg,
        string languageCode,
        CancellationToken cancellationToken)
    {
        var requestedLanguage = languageCode?.Trim();
        if (!Regex.IsMatch(address.CountryCode, "^[A-Z]{2}$", RegexOptions.CultureInvariant) ||
            !Api.DTOs.DtoValidation.IsValidPostalCode(address.PostalCode, address.CountryCode) ||
            itemsTotal < 0 ||
            totalWeightKg < 0 ||
            string.IsNullOrWhiteSpace(requestedLanguage) ||
            !Regex.IsMatch(requestedLanguage, "^[a-z]{2}(?:-[A-Z]{2})?$", RegexOptions.CultureInvariant))
        {
            throw new ShippingQuoteException(
                ShippingQuoteFailure.InvalidAddress,
                "The delivery address or shipping totals are invalid.");
        }

        var zones = await context.ShippingZones
            .AsNoTracking()
            .Where(zone => zone.IsActive)
            .Include(zone => zone.Translations)
            .Include(zone => zone.Rates)
                .ThenInclude(rate => rate.VatRate)
            .ToListAsync(cancellationToken);

        var matchingZones = new List<(ShippingZone Zone, int Specificity)>();
        foreach (var zone in zones)
        {
            var countries = ParseCountryCodes(zone);
            if (!countries.Contains(address.CountryCode, StringComparer.Ordinal))
                continue;

            var prefixes = ParsePrefixes(zone);
            if (prefixes.Count == 0)
            {
                matchingZones.Add((zone, 0));
                continue;
            }

            var matchingPrefixLength = prefixes
                .Where(prefix => address.PostalCode.StartsWith(prefix, StringComparison.Ordinal))
                .Select(prefix => prefix.Length)
                .DefaultIfEmpty(-1)
                .Max();
            if (matchingPrefixLength >= 0)
                matchingZones.Add((zone, matchingPrefixLength));
        }

        if (matchingZones.Count == 0)
        {
            throw new ShippingQuoteException(
                ShippingQuoteFailure.NoApplicableZone,
                "No active shipping zone matches the delivery address.");
        }

        var bestSpecificity = matchingZones.Max(match => match.Specificity);
        var bestMatches = matchingZones
            .Where(match => match.Specificity == bestSpecificity)
            .ToArray();
        if (bestMatches.Length != 1)
        {
            throw new ShippingQuoteException(
                ShippingQuoteFailure.AmbiguousZone,
                "More than one active shipping zone matches the delivery address with equal specificity.");
        }

        var selectedZone = bestMatches[0].Zone;
        if (selectedZone.FreeShippingThreshold is < 0)
            throw InvalidZoneConfiguration();

        var requestedTranslation = selectedZone.Translations
            .FirstOrDefault(item => item.LanguageCode == requestedLanguage);
        var defaultTranslation = selectedZone.Translations
            .FirstOrDefault(item => item.LanguageCode == defaultLanguage);
        var zoneName = requestedTranslation?.Name ?? defaultTranslation?.Name ?? string.Empty;
        var estimatedDeliveryText = requestedTranslation?.EstimatedDeliveryText
            ?? defaultTranslation?.EstimatedDeliveryText
            ?? string.Empty;

        var rates = selectedZone.Rates.Where(rate => rate.IsActive).ToArray();
        if (rates.Any(rate =>
                rate.MinWeightKg < 0 ||
                rate.MaxWeightKg <= rate.MinWeightKg ||
                rate.Price < 0 ||
                rate.VatRate is null ||
                !rate.VatRate.IsActive ||
                rate.VatRate.Percentage < 0))
        {
            throw InvalidZoneConfiguration();
        }

        if (selectedZone.FreeShippingThreshold is decimal threshold && itemsTotal >= threshold)
        {
            return new ShippingQuoteDto(
                selectedZone.Id,
                selectedZone.Code,
                zoneName,
                0m,
                0m,
                0m,
                true,
                estimatedDeliveryText);
        }

        if (rates.Length == 0)
        {
            throw new ShippingQuoteException(
                ShippingQuoteFailure.NoApplicableRate,
                "The selected shipping zone has no active shipping rates.");
        }

        var highestMaxWeight = rates.Max(rate => rate.MaxWeightKg);
        var applicableRates = rates.Where(rate =>
                totalWeightKg >= rate.MinWeightKg &&
                (totalWeightKg < rate.MaxWeightKg ||
                 totalWeightKg == rate.MaxWeightKg && rate.MaxWeightKg == highestMaxWeight))
            .ToArray();

        if (applicableRates.Length == 0)
        {
            throw new ShippingQuoteException(
                ShippingQuoteFailure.NoApplicableRate,
                "No active shipping rate matches the order weight.");
        }

        if (applicableRates.Length != 1)
            throw InvalidZoneConfiguration();

        var selectedRate = applicableRates[0];
        var shippingNet = Math.Round(
            selectedRate.Price / (1 + selectedRate.VatRate!.Percentage / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var shippingTax = selectedRate.Price - shippingNet;

        return new ShippingQuoteDto(
            selectedZone.Id,
            selectedZone.Code,
            zoneName,
            shippingNet,
            shippingTax,
            selectedRate.Price,
            false,
            estimatedDeliveryText);
    }

    private static IReadOnlySet<string> ParseCountryCodes(ShippingZone zone)
    {
        var values = zone.CountryCodes.Split(',');
        if (values.Length == 0 || values.Any(value =>
                !Regex.IsMatch(value.Trim(), "^[A-Z]{2}$", RegexOptions.CultureInvariant)))
        {
            throw InvalidZoneConfiguration();
        }

        return values.Select(value => value.Trim()).ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlyList<string> ParsePrefixes(ShippingZone zone)
    {
        if (string.IsNullOrWhiteSpace(zone.PostalCodePrefixes))
            return [];

        var prefixes = zone.PostalCodePrefixes.Split(',');
        if (prefixes.Length == 0 || prefixes.Any(prefix =>
                !Regex.IsMatch(prefix.Trim(), "^[A-Z0-9]+$", RegexOptions.CultureInvariant)))
        {
            throw InvalidZoneConfiguration();
        }

        return prefixes.Select(prefix => prefix.Trim()).Distinct(StringComparer.Ordinal).ToArray();
    }

    private static ShippingQuoteException InvalidZoneConfiguration() =>
        new(ShippingQuoteFailure.InvalidZoneConfiguration, "The selected shipping configuration is invalid.");
}

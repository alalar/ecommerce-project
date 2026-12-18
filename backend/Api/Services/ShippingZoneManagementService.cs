using Api.Data;
using Api.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public interface IShippingZoneManagementService
{
    Task<IReadOnlyList<ShippingZoneDto>> GetAllAsync(CancellationToken ct);
    Task<ShippingZoneDto?> GetByIdAsync(int id, CancellationToken ct);
    Task<ShippingZoneDto> CreateAsync(ShippingZoneUpsertRequestDto request, CancellationToken ct);
    Task<ShippingZoneDto?> UpdateAsync(int id, ShippingZoneUpsertRequestDto request, CancellationToken ct);
    Task<bool> DeactivateAsync(int id, CancellationToken ct);
}

public sealed class ShippingZoneManagementService(AppDbContext context) : IShippingZoneManagementService
{
    public async Task<IReadOnlyList<ShippingZoneDto>> GetAllAsync(CancellationToken ct) =>
        (await context.ShippingZones.AsNoTracking().Include(x => x.Translations).Include(x => x.Rates)
            .OrderBy(x => x.Id).ToListAsync(ct)).Select(Map).ToArray();

    public async Task<ShippingZoneDto?> GetByIdAsync(int id, CancellationToken ct)
    {
        var entity = await context.ShippingZones.AsNoTracking().Include(x => x.Translations).Include(x => x.Rates)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<ShippingZoneDto> CreateAsync(ShippingZoneUpsertRequestDto request, CancellationToken ct)
    {
        await ValidateRequest(request, ct);
        var entity = new ShippingZone();
        Apply(entity, request);
        context.ShippingZones.Add(entity);
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<ShippingZoneDto?> UpdateAsync(int id, ShippingZoneUpsertRequestDto request, CancellationToken ct)
    {
        await ValidateRequest(request, ct);
        var entity = await context.ShippingZones.Include(x => x.Translations).Include(x => x.Rates)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return null;

        entity.Code = request.Code;
        entity.CountryCodes = request.CountryCodes;
        entity.PostalCodePrefixes = request.PostalCodePrefixes;
        entity.FreeShippingThreshold = request.FreeShippingThreshold;
        entity.IsActive = request.IsActive;
        SyncTranslations(entity, request);
        context.ShippingRates.RemoveRange(entity.Rates);
        entity.Rates = request.Rates.Select(x => new ShippingRate
        {
            MinWeightKg = x.MinWeightKg,
            MaxWeightKg = x.MaxWeightKg,
            Price = x.Price,
            VatRateId = x.VatRateId,
            IsActive = x.IsActive
        }).ToList();
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<bool> DeactivateAsync(int id, CancellationToken ct)
    {
        var entity = await context.ShippingZones.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        entity.IsActive = false;
        await SaveAsync(ct);
        return true;
    }

    private async Task ValidateRequest(ShippingZoneUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        var ids = request.Rates.Select(x => x.VatRateId).Distinct().ToArray();
        if (ids.Length == 0) return;
        var found = await context.VatRates.CountAsync(x => ids.Contains(x.Id), ct);
        if (found != ids.Length)
            throw new ManagementResourceException(StatusCodes.Status400BadRequest, "One or more VAT rate IDs do not exist.");
    }

    private static void Apply(ShippingZone entity, ShippingZoneUpsertRequestDto request)
    {
        entity.Code = request.Code;
        entity.CountryCodes = request.CountryCodes;
        entity.PostalCodePrefixes = request.PostalCodePrefixes;
        entity.FreeShippingThreshold = request.FreeShippingThreshold;
        entity.IsActive = request.IsActive;
        entity.Translations = request.Translations.Select(x => new ShippingZoneTranslation
        {
            LanguageCode = x.LanguageCode,
            Name = x.Name,
            EstimatedDeliveryText = x.EstimatedDeliveryText
        }).ToList();
        entity.Rates = request.Rates.Select(x => new ShippingRate
        {
            MinWeightKg = x.MinWeightKg,
            MaxWeightKg = x.MaxWeightKg,
            Price = x.Price,
            VatRateId = x.VatRateId,
            IsActive = x.IsActive
        }).ToList();
    }

    private static void SyncTranslations(ShippingZone entity, ShippingZoneUpsertRequestDto request)
    {
        var old = entity.Translations.ToDictionary(x => x.LanguageCode, StringComparer.OrdinalIgnoreCase);
        var incoming = request.Translations.ToDictionary(x => x.LanguageCode, StringComparer.OrdinalIgnoreCase);
        foreach (var translation in entity.Translations.Where(x => !incoming.ContainsKey(x.LanguageCode)).ToArray())
            entity.Translations.Remove(translation);
        foreach (var input in request.Translations)
        {
            if (old.TryGetValue(input.LanguageCode, out var existing))
            {
                existing.Name = input.Name;
                existing.EstimatedDeliveryText = input.EstimatedDeliveryText;
            }
            else
            {
                entity.Translations.Add(new ShippingZoneTranslation
                {
                    LanguageCode = input.LanguageCode,
                    Name = input.Name,
                    EstimatedDeliveryText = input.EstimatedDeliveryText
                });
            }
        }
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await context.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            throw new ManagementResourceException(StatusCodes.Status409Conflict, "The shipping zone conflicts with an existing unique value or reference.");
        }
    }

    private static void ValidateTranslations(IEnumerable<string> languages)
    {
        if (languages.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ManagementResourceException(StatusCodes.Status400BadRequest, "Translation language codes must be unique.");
    }

    private static ShippingZoneDto Map(ShippingZone x) => new(
        x.Id,
        x.Code,
        x.CountryCodes,
        x.PostalCodePrefixes,
        x.FreeShippingThreshold,
        x.IsActive,
        x.Translations.OrderBy(t => t.LanguageCode)
            .Select(t => new ShippingZoneTranslationDto(t.Id, t.LanguageCode, t.Name, t.EstimatedDeliveryText ?? string.Empty)).ToArray(),
        x.Rates.OrderBy(r => r.MinWeightKg).ThenBy(r => r.Id)
            .Select(r => new ShippingRateDto(r.Id, r.MinWeightKg, r.MaxWeightKg, r.Price, r.VatRateId, r.IsActive)).ToArray());
}

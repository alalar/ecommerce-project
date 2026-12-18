using Api.Data;
using Api.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Services;

public interface IPaymentMethodManagementService
{
    Task<IReadOnlyList<PublicPaymentMethodDto>> GetActiveAsync(
        string languageCode,
        CancellationToken ct);
    Task<IReadOnlyList<PaymentMethodDto>> GetAllAsync(CancellationToken ct);
    Task<PaymentMethodDto?> GetByIdAsync(int id, CancellationToken ct);
    Task<PaymentMethodDto> CreateAsync(PaymentMethodUpsertRequestDto request, CancellationToken ct);
    Task<PaymentMethodDto?> UpdateAsync(int id, PaymentMethodUpsertRequestDto request, CancellationToken ct);
    Task<bool> DeactivateAsync(int id, CancellationToken ct);
}

public sealed class PaymentMethodManagementService(
    AppDbContext context,
    IOptions<LocalizationOptions> localizationOptions) : IPaymentMethodManagementService
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    public async Task<IReadOnlyList<PublicPaymentMethodDto>> GetActiveAsync(
        string languageCode,
        CancellationToken ct)
    {
        var methods = await context.PaymentMethods.AsNoTracking().Include(x => x.Translations)
            .Where(x => x.IsActive).OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToListAsync(ct);

        return methods.Select(method =>
        {
            var requestedTranslation = method.Translations
                .FirstOrDefault(item => item.LanguageCode == languageCode);
            var defaultTranslation = method.Translations
                .FirstOrDefault(item => item.LanguageCode == defaultLanguage);
            return new PublicPaymentMethodDto(
                method.Id,
                method.Code,
                requestedTranslation?.Name ?? defaultTranslation?.Name ?? string.Empty,
                requestedTranslation?.Description ?? defaultTranslation?.Description ?? string.Empty,
                method.DisplayOrder);
        }).ToArray();
    }

    public async Task<IReadOnlyList<PaymentMethodDto>> GetAllAsync(CancellationToken ct) =>
        (await context.PaymentMethods.AsNoTracking().Include(x => x.Translations)
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToListAsync(ct))
        .Select(Map).ToArray();

    public async Task<PaymentMethodDto?> GetByIdAsync(int id, CancellationToken ct)
    {
        var entity = await context.PaymentMethods.AsNoTracking().Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<PaymentMethodDto> CreateAsync(PaymentMethodUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request);
        var entity = new PaymentMethod
        {
            Code = request.Code,
            IsActive = request.IsActive,
            DisplayOrder = request.DisplayOrder,
            Translations = request.Translations.Select(x => new PaymentMethodTranslation
            {
                LanguageCode = x.LanguageCode,
                Name = x.Name,
                Description = x.Description
            }).ToList()
        };
        context.PaymentMethods.Add(entity);
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<PaymentMethodDto?> UpdateAsync(int id, PaymentMethodUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request);
        var entity = await context.PaymentMethods.Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return null;

        entity.Code = request.Code;
        entity.IsActive = request.IsActive;
        entity.DisplayOrder = request.DisplayOrder;
        var old = entity.Translations.ToDictionary(x => x.LanguageCode, StringComparer.OrdinalIgnoreCase);
        var incoming = request.Translations.ToDictionary(x => x.LanguageCode, StringComparer.OrdinalIgnoreCase);
        foreach (var translation in entity.Translations.Where(x => !incoming.ContainsKey(x.LanguageCode)).ToArray())
            entity.Translations.Remove(translation);
        foreach (var input in request.Translations)
        {
            if (old.TryGetValue(input.LanguageCode, out var existing))
            {
                existing.Name = input.Name;
                existing.Description = input.Description;
            }
            else
            {
                entity.Translations.Add(new PaymentMethodTranslation
                {
                    LanguageCode = input.LanguageCode,
                    Name = input.Name,
                    Description = input.Description
                });
            }
        }

        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<bool> DeactivateAsync(int id, CancellationToken ct)
    {
        var entity = await context.PaymentMethods.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        entity.IsActive = false;
        await SaveAsync(ct);
        return true;
    }

    private static void ValidateTranslations(PaymentMethodUpsertRequestDto request)
    {
        if (request.Translations.Select(x => x.LanguageCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Translations.Count)
            throw new ManagementResourceException(StatusCodes.Status400BadRequest, "Translation language codes must be unique.");
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await context.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            throw new ManagementResourceException(StatusCodes.Status409Conflict, "The payment method conflicts with an existing unique value.");
        }
    }

    private static PaymentMethodDto Map(PaymentMethod x) => new(
        x.Id,
        x.Code,
        x.IsActive,
        x.DisplayOrder,
        x.Translations.OrderBy(t => t.LanguageCode)
            .Select(t => new PaymentMethodTranslationDto(t.Id, t.LanguageCode, t.Name, t.Description ?? string.Empty)).ToArray());
}

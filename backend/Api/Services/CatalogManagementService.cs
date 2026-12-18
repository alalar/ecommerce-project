using Api.Data;
using Api.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public sealed class ManagementResourceException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public interface ICatalogManagementService
{
    Task<IReadOnlyList<ProductCategoryAdminDto>> GetCategoriesAsync(CancellationToken ct);
    Task<ProductCategoryAdminDto?> GetCategoryAsync(int id, CancellationToken ct);
    Task<ProductCategoryAdminDto> CreateCategoryAsync(ProductCategoryUpsertRequestDto request, CancellationToken ct);
    Task<ProductCategoryAdminDto?> UpdateCategoryAsync(int id, ProductCategoryUpsertRequestDto request, CancellationToken ct);
    Task<bool> DeactivateCategoryAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<VatRateDto>> GetVatRatesAsync(CancellationToken ct);
    Task<VatRateDto?> GetVatRateAsync(int id, CancellationToken ct);
    Task<VatRateDto> CreateVatRateAsync(VatRateUpsertRequestDto request, CancellationToken ct);
    Task<VatRateDto?> UpdateVatRateAsync(int id, VatRateUpsertRequestDto request, CancellationToken ct);
    Task<bool> DeactivateVatRateAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<SalesUnitDto>> GetSalesUnitsAsync(CancellationToken ct);
    Task<SalesUnitDto?> GetSalesUnitAsync(int id, CancellationToken ct);
    Task<SalesUnitDto> CreateSalesUnitAsync(SalesUnitUpsertRequestDto request, CancellationToken ct);
    Task<SalesUnitDto?> UpdateSalesUnitAsync(int id, SalesUnitUpsertRequestDto request, CancellationToken ct);
    Task<bool> DeactivateSalesUnitAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<ProductAdminDto>> GetProductsAsync(CancellationToken ct);
    Task<ProductAdminDto?> GetProductAsync(int id, CancellationToken ct);
    Task<ProductAdminDto> CreateProductAsync(ProductUpsertRequestDto request, CancellationToken ct);
    Task<ProductAdminDto?> UpdateProductAsync(int id, ProductUpsertRequestDto request, CancellationToken ct);
    Task<bool> DeactivateProductAsync(int id, CancellationToken ct);
}

public sealed class CatalogManagementService(AppDbContext context) : ICatalogManagementService
{
    public async Task<IReadOnlyList<ProductCategoryAdminDto>> GetCategoriesAsync(CancellationToken ct) =>
        (await context.ProductCategories.AsNoTracking().Include(x => x.Translations)
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToListAsync(ct))
        .Select(Map).ToArray();

    public async Task<ProductCategoryAdminDto?> GetCategoryAsync(int id, CancellationToken ct)
    {
        var entity = await context.ProductCategories.AsNoTracking().Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<ProductCategoryAdminDto> CreateCategoryAsync(ProductCategoryUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        var entity = new ProductCategory { UrlSlug = request.UrlSlug, IsActive = request.IsActive, DisplayOrder = request.DisplayOrder };
        entity.Translations = request.Translations.Select(x => new ProductCategoryTranslation
        {
            LanguageCode = x.LanguageCode, Name = x.Name, Description = x.Description
        }).ToList();
        context.ProductCategories.Add(entity);
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<ProductCategoryAdminDto?> UpdateCategoryAsync(int id, ProductCategoryUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        var entity = await context.ProductCategories.Include(x => x.Translations).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return null;
        entity.UrlSlug = request.UrlSlug;
        entity.IsActive = request.IsActive;
        entity.DisplayOrder = request.DisplayOrder;
        Sync(entity.Translations, request.Translations, x => x.LanguageCode,
            (current, input) => { current.Name = input.Name; current.Description = input.Description; },
            x => x.LanguageCode,
            input => new ProductCategoryTranslation { LanguageCode = input.LanguageCode, Name = input.Name, Description = input.Description });
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<bool> DeactivateCategoryAsync(int id, CancellationToken ct)
    {
        var entity = await context.ProductCategories.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        entity.IsActive = false;
        await SaveAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<VatRateDto>> GetVatRatesAsync(CancellationToken ct) =>
        (await context.VatRates.AsNoTracking().Include(x => x.Translations).OrderBy(x => x.Id).ToListAsync(ct))
        .Select(Map).ToArray();

    public async Task<VatRateDto?> GetVatRateAsync(int id, CancellationToken ct)
    {
        var entity = await context.VatRates.AsNoTracking().Include(x => x.Translations).FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<VatRateDto> CreateVatRateAsync(VatRateUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        if (request.IsDefault)
        {
            var currentDefaults = await context.VatRates.Where(x => x.IsDefault).ToListAsync(ct);
            foreach (var currentDefault in currentDefaults)
                currentDefault.IsDefault = false;
        }

        var entity = new VatRate { Percentage = request.Percentage, IsDefault = request.IsDefault, IsActive = request.IsActive };
        entity.Translations = request.Translations.Select(x => new VatRateTranslation
        {
            LanguageCode = x.LanguageCode, Description = x.Description
        }).ToList();
        context.VatRates.Add(entity);
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<VatRateDto?> UpdateVatRateAsync(int id, VatRateUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        var entity = await context.VatRates.Include(x => x.Translations).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return null;
        if (request.IsDefault)
        {
            var currentDefaults = await context.VatRates
                .Where(x => x.IsDefault && x.Id != id)
                .ToListAsync(ct);
            foreach (var currentDefault in currentDefaults)
                currentDefault.IsDefault = false;
        }

        entity.Percentage = request.Percentage;
        entity.IsDefault = request.IsDefault;
        entity.IsActive = request.IsActive;
        Sync(entity.Translations, request.Translations, x => x.LanguageCode,
            (current, input) => current.Description = input.Description,
            x => x.LanguageCode,
            input => new VatRateTranslation { LanguageCode = input.LanguageCode, Description = input.Description });
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<bool> DeactivateVatRateAsync(int id, CancellationToken ct)
    {
        var entity = await context.VatRates.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        entity.IsActive = false;
        entity.IsDefault = false;
        await SaveAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<SalesUnitDto>> GetSalesUnitsAsync(CancellationToken ct) =>
        (await context.SalesUnits.AsNoTracking().Include(x => x.Translations).OrderBy(x => x.Id).ToListAsync(ct))
        .Select(Map).ToArray();

    public async Task<SalesUnitDto?> GetSalesUnitAsync(int id, CancellationToken ct)
    {
        var entity = await context.SalesUnits.AsNoTracking().Include(x => x.Translations).FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<SalesUnitDto> CreateSalesUnitAsync(SalesUnitUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        var entity = new SalesUnit { Code = request.Code, IsActive = request.IsActive };
        entity.Translations = request.Translations.Select(x => new SalesUnitTranslation
        {
            LanguageCode = x.LanguageCode, Name = x.Name, ShortName = x.ShortName
        }).ToList();
        context.SalesUnits.Add(entity);
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<SalesUnitDto?> UpdateSalesUnitAsync(int id, SalesUnitUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        var entity = await context.SalesUnits.Include(x => x.Translations).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return null;
        entity.Code = request.Code;
        entity.IsActive = request.IsActive;
        Sync(entity.Translations, request.Translations, x => x.LanguageCode,
            (current, input) => { current.Name = input.Name; current.ShortName = input.ShortName; },
            x => x.LanguageCode,
            input => new SalesUnitTranslation { LanguageCode = input.LanguageCode, Name = input.Name, ShortName = input.ShortName });
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<bool> DeactivateSalesUnitAsync(int id, CancellationToken ct)
    {
        var entity = await context.SalesUnits.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        entity.IsActive = false;
        await SaveAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<ProductAdminDto>> GetProductsAsync(CancellationToken ct) =>
        (await context.Products.AsNoTracking().Include(x => x.Translations).Include(x => x.Images)
            .OrderBy(x => x.Id).ToListAsync(ct)).Select(Map).ToArray();

    public async Task<ProductAdminDto?> GetProductAsync(int id, CancellationToken ct)
    {
        var entity = await context.Products.AsNoTracking().Include(x => x.Translations).Include(x => x.Images)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : Map(entity);
    }

    public async Task<ProductAdminDto> CreateProductAsync(ProductUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        await ValidateProductReferencesAsync(request, ct);
        var entity = new Product { CreatedAt = DateTime.UtcNow };
        Apply(entity, request);
        entity.Images = request.Images.Select(x => new ProductImage
        {
            ImageUrl = x.ImageUrl, AltText = x.AltText, IsMain = x.IsMain, DisplayOrder = x.DisplayOrder
        }).ToList();
        context.Products.Add(entity);
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<ProductAdminDto?> UpdateProductAsync(int id, ProductUpsertRequestDto request, CancellationToken ct)
    {
        ValidateTranslations(request.Translations.Select(x => x.LanguageCode));
        await ValidateProductReferencesAsync(request, ct);
        var entity = await context.Products.Include(x => x.Translations).Include(x => x.Images).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return null;
        Apply(entity, request);
        Sync(entity.Translations, request.Translations, x => x.LanguageCode,
            (current, input) => { current.Name = input.Name; current.Description = input.Description; },
            x => x.LanguageCode,
            input => new ProductTranslation { LanguageCode = input.LanguageCode, Name = input.Name, Description = input.Description });
        context.ProductImages.RemoveRange(entity.Images);
        entity.Images = request.Images.Select(x => new ProductImage
        {
            ImageUrl = x.ImageUrl, AltText = x.AltText, IsMain = x.IsMain, DisplayOrder = x.DisplayOrder
        }).ToList();
        await SaveAsync(ct);
        return Map(entity);
    }

    public async Task<bool> DeactivateProductAsync(int id, CancellationToken ct)
    {
        var entity = await context.Products.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return false;
        entity.IsActive = false;
        await SaveAsync(ct);
        return true;
    }

    private async Task ValidateProductReferencesAsync(ProductUpsertRequestDto request, CancellationToken ct)
    {
        if (!await context.VatRates.AnyAsync(x => x.Id == request.VatRateId, ct) ||
            !await context.ProductCategories.AnyAsync(x => x.Id == request.ProductCategoryId, ct) ||
            !await context.SalesUnits.AnyAsync(x => x.Id == request.SalesUnitId, ct))
            throw new ManagementResourceException(StatusCodes.Status400BadRequest, "One or more catalog reference IDs do not exist.");
    }

    private static void Apply(Product entity, ProductUpsertRequestDto request)
    {
        entity.Sku = request.Sku;
        entity.Upc = request.Upc;
        entity.Ean = request.Ean;
        entity.ExternalId = request.ExternalId;
        entity.UrlSlug = request.UrlSlug;
        entity.Price = request.Price;
        entity.VatRateId = request.VatRateId;
        entity.ProductCategoryId = request.ProductCategoryId;
        entity.SalesUnitId = request.SalesUnitId;
        entity.CoveragePerUnit = request.CoveragePerUnit;
        entity.WeightKg = request.WeightKg;
        entity.LengthCm = request.LengthCm;
        entity.WidthCm = request.WidthCm;
        entity.HeightCm = request.HeightCm;
        entity.StockQuantity = request.StockQuantity;
        entity.IsActive = request.IsActive;
        if (entity.Translations.Count == 0)
            entity.Translations = request.Translations.Select(x => new ProductTranslation
            {
                LanguageCode = x.LanguageCode, Name = x.Name, Description = x.Description
            }).ToList();
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await context.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            throw new ManagementResourceException(StatusCodes.Status409Conflict, "The resource conflicts with an existing unique value or reference.");
        }
    }

    private static void ValidateTranslations(IEnumerable<string> languages)
    {
        if (languages.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ManagementResourceException(StatusCodes.Status400BadRequest, "Translation language codes must be unique.");
    }

    private static void Sync<TInput, TEntity>(
        ICollection<TEntity> current,
        IEnumerable<TInput> inputs,
        Func<TEntity, string> language,
        Action<TEntity, TInput> update,
        Func<TInput, string> inputLanguage,
        Func<TInput, TEntity> create) where TEntity : class
    {
        var inputList = inputs.ToArray();
        var byLanguage = current.ToDictionary(language, StringComparer.OrdinalIgnoreCase);
        var wanted = inputList.Select(inputLanguage).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var old in current.Where(x => !wanted.Contains(language(x))).ToArray())
            current.Remove(old);
        foreach (var input in inputList)
        {
            var code = inputLanguage(input);
            if (byLanguage.TryGetValue(code, out var existing)) update(existing, input);
            else current.Add(create(input));
        }
    }

    private static ProductCategoryAdminDto Map(ProductCategory x) => new(x.Id, x.UrlSlug, x.IsActive, x.DisplayOrder,
        x.Translations.OrderBy(t => t.LanguageCode).Select(t => new ProductCategoryTranslationDto(t.Id, t.LanguageCode, t.Name, t.Description)).ToArray());
    private static VatRateDto Map(VatRate x) => new(x.Id, x.Percentage, x.IsDefault, x.IsActive,
        x.Translations.OrderBy(t => t.LanguageCode).Select(t => new VatRateTranslationDto(t.Id, t.LanguageCode, t.Description)).ToArray());
    private static SalesUnitDto Map(SalesUnit x) => new(x.Id, x.Code, x.IsActive,
        x.Translations.OrderBy(t => t.LanguageCode).Select(t => new SalesUnitTranslationDto(t.Id, t.LanguageCode, t.Name, t.ShortName)).ToArray());
    private static ProductAdminDto Map(Product x) => new(x.Id, x.Sku, x.Upc, x.Ean, x.ExternalId, x.UrlSlug, x.Price,
        x.VatRateId, x.ProductCategoryId, x.SalesUnitId, x.CoveragePerUnit, x.WeightKg, x.LengthCm, x.WidthCm, x.HeightCm,
        x.StockQuantity, x.IsActive, new DateTimeOffset(DateTime.SpecifyKind(x.CreatedAt, DateTimeKind.Utc)),
        x.Translations.OrderBy(t => t.LanguageCode).Select(t => new ProductTranslationDto(t.Id, t.LanguageCode, t.Name, t.Description)).ToArray(),
        x.Images.OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id).Select(i => new ProductImageAdminDto(i.Id, i.ImageUrl, i.AltText, i.IsMain, i.DisplayOrder)).ToArray());
}

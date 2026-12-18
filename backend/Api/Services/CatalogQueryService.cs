using Api.Data;
using Api.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Services;

public interface ICatalogQueryService
{
    Task<IReadOnlyList<ProductCategoryDto>> GetCategoriesAsync(
        string languageCode,
        CancellationToken cancellationToken);

    Task<PagedResult<ProductListItemDto>> GetProductsAsync(
        string languageCode,
        string? categorySlug,
        int offset,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<ProductDetailsDto?> GetProductAsync(
        string slug,
        string languageCode,
        CancellationToken cancellationToken);
}

public sealed class CatalogQueryService(
    AppDbContext context,
    IOptions<LocalizationOptions> localizationOptions) : ICatalogQueryService
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    public async Task<IReadOnlyList<ProductCategoryDto>> GetCategoriesAsync(
        string languageCode,
        CancellationToken cancellationToken)
    {
        return await context.ProductCategories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.DisplayOrder)
            .ThenBy(category => category.Id)
            .Select(category => new ProductCategoryDto(
                category.Id,
                category.UrlSlug,
                category.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? category.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? string.Empty,
                category.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Description)
                    .FirstOrDefault()
                    ?? category.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Description)
                        .FirstOrDefault()
                    ?? string.Empty,
                category.DisplayOrder))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<ProductListItemDto>> GetProductsAsync(
        string languageCode,
        string? categorySlug,
        int offset,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var products = GetVisibleProducts();

        if (!string.IsNullOrWhiteSpace(categorySlug))
            products = products.Where(product => product.ProductCategory!.UrlSlug == categorySlug);

        var totalCount = await products.CountAsync(cancellationToken);
        var items = await products
            .OrderBy(product => product.Id)
            .Skip(offset)
            .Take(pageSize)
            .Select(product => new ProductListItemDto(
                product.Id,
                product.Sku,
                product.UrlSlug,
                product.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Description)
                    .FirstOrDefault()
                    ?? product.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Description)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.Price,
                product.VatRate!.Percentage,
                product.SalesUnit!.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.SalesUnit.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.ShortName)
                    .FirstOrDefault()
                    ?? product.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.ShortName)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.CoveragePerUnit,
                product.StockQuantity > 0,
                product.Images
                    .OrderByDescending(image => image.IsMain)
                    .ThenBy(image => image.DisplayOrder)
                    .Select(image => image.ImageUrl)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductListItemDto>(items, page, pageSize, totalCount);
    }

    public async Task<ProductDetailsDto?> GetProductAsync(
        string slug,
        string languageCode,
        CancellationToken cancellationToken)
    {
        return await GetVisibleProducts()
            .Where(product => product.UrlSlug == slug)
            .Select(product => new ProductDetailsDto(
                product.Id,
                product.Sku,
                product.Upc,
                product.Ean,
                product.UrlSlug,
                product.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Description)
                    .FirstOrDefault()
                    ?? product.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Description)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.Price,
                product.VatRate!.Percentage,
                product.SalesUnit!.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.SalesUnit.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.ShortName)
                    .FirstOrDefault()
                    ?? product.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.ShortName)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.CoveragePerUnit,
                    product.StockQuantity > 0,
                product.WeightKg,
                product.LengthCm,
                product.WidthCm,
                product.HeightCm,
                product.ProductCategory!.UrlSlug,
                product.ProductCategory.Translations
                    .Where(translation => translation.LanguageCode == languageCode)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.ProductCategory.Translations
                        .Where(translation => translation.LanguageCode == defaultLanguage)
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.Images
                    .OrderByDescending(image => image.IsMain)
                    .ThenBy(image => image.DisplayOrder)
                    .Select(image => new ProductImageDto(
                        image.ImageUrl,
                        image.AltText,
                        image.IsMain,
                        image.DisplayOrder))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private IQueryable<Product> GetVisibleProducts() =>
        context.Products
            .AsNoTracking()
            .Where(product =>
                product.IsActive &&
                product.ProductCategory != null &&
                product.ProductCategory.IsActive &&
                product.SalesUnit != null &&
                product.SalesUnit.IsActive &&
                product.VatRate != null &&
                product.VatRate.IsActive);
}

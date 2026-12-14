using Api.Data;
using Api.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/catalog")]
public sealed class CatalogController(AppDbContext context) : ControllerBase
{
    [HttpGet("categories")]
    [ProducesResponseType<IReadOnlyList<ProductCategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductCategoryDto>>> GetCategories(
        [FromQuery] string languageCode = "es",
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeLanguage(languageCode, out var language))
            return InvalidLanguageCode();

        var categories = await context.ProductCategories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.DisplayOrder)
            .ThenBy(category => category.Id)
            .Select(category => new ProductCategoryDto(
                category.Id,
                category.UrlSlug,
                category.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? category.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? category.UrlSlug,
                category.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Description)
                    .FirstOrDefault()
                    ?? category.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Description)
                        .FirstOrDefault()
                    ?? string.Empty,
                category.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Ok(categories);
    }

    [HttpGet("products")]
    [ProducesResponseType<PagedResult<ProductListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProductListItemDto>>> GetProducts(
        [FromQuery] string languageCode = "es",
        [FromQuery] string? categorySlug = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeLanguage(languageCode, out var language))
            return InvalidLanguageCode();

        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid pagination",
                Detail = "Page must be greater than zero and pageSize must be between 1 and 100.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var products = context.Products
            .AsNoTracking()
            .Where(product => product.IsActive);

        if (!string.IsNullOrWhiteSpace(categorySlug))
            products = products.Where(product =>
                product.ProductCategory != null &&
                product.ProductCategory.IsActive &&
                product.ProductCategory.UrlSlug == categorySlug);

        var totalCount = await products.CountAsync(cancellationToken);
        var items = await products
            .OrderBy(product => product.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(product => new ProductListItemDto(
                product.Id,
                product.Sku,
                product.UrlSlug,
                product.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? product.UrlSlug,
                product.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Description)
                    .FirstOrDefault()
                    ?? product.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Description)
                        .FirstOrDefault()
                    ?? string.Empty,
                product.Price,
                product.VatRate!.Percentage,
                product.SalesUnit!.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? product.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Name)
                        .FirstOrDefault(),
                product.SalesUnit.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.ShortName)
                    .FirstOrDefault()
                    ?? product.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.ShortName)
                        .FirstOrDefault(),
                product.CoveragePerUnit,
                product.StockQuantity > 0,
                product.Images
                    .OrderByDescending(image => image.IsMain)
                    .ThenBy(image => image.DisplayOrder)
                    .Select(image => image.ImageUrl)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<ProductListItemDto>(items, page, pageSize, totalCount));
    }

    [HttpGet("products/{slug}")]
    [ProducesResponseType<ProductDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailsDto>> GetProduct(
        string slug,
        [FromQuery] string languageCode = "es",
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeLanguage(languageCode, out var language))
            return InvalidLanguageCode();

        var product = await context.Products
            .AsNoTracking()
            .Where(item => item.IsActive && item.UrlSlug == slug)
            .Select(item => new ProductDetailsDto(
                item.Id,
                item.Sku,
                item.Upc,
                item.Ean,
                item.UrlSlug,
                item.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? item.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? item.UrlSlug,
                item.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Description)
                    .FirstOrDefault()
                    ?? item.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Description)
                        .FirstOrDefault()
                    ?? string.Empty,
                item.Price,
                item.VatRate!.Percentage,
                item.SalesUnit!.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? item.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Name)
                        .FirstOrDefault(),
                item.SalesUnit.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.ShortName)
                    .FirstOrDefault()
                    ?? item.SalesUnit.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.ShortName)
                        .FirstOrDefault(),
                item.CoveragePerUnit,
                item.WeightKg,
                item.LengthCm,
                item.WidthCm,
                item.HeightCm,
                item.ProductCategory!.UrlSlug,
                item.ProductCategory.Translations
                    .Where(translation => translation.LanguageCode == language)
                    .Select(translation => translation.Name)
                    .FirstOrDefault()
                    ?? item.ProductCategory.Translations
                        .Where(translation => translation.LanguageCode == "es")
                        .Select(translation => translation.Name)
                        .FirstOrDefault()
                    ?? item.ProductCategory.UrlSlug,
                item.Images
                    .OrderByDescending(image => image.IsMain)
                    .ThenBy(image => image.DisplayOrder)
                    .Select(image => new ProductImageDto(
                        image.ImageUrl,
                        image.AltText,
                        image.IsMain,
                        image.DisplayOrder))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        return product is null ? NotFound() : Ok(product);
    }

    private static bool TryNormalizeLanguage(string languageCode, out string language)
    {
        language = languageCode.Trim().ToLowerInvariant();
        return language is "es" or "en";
    }

    private BadRequestObjectResult InvalidLanguageCode() =>
        BadRequest(new ProblemDetails
        {
            Title = "Invalid languageCode",
            Detail = "Supported language codes are 'es' and 'en'.",
            Status = StatusCodes.Status400BadRequest
        });
}

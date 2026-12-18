using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/catalog")]
public sealed class CatalogController(
    ICatalogQueryService catalogService,
    IOptions<LocalizationOptions> localizationOptions) : ControllerBase
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    [HttpGet("categories")]
    [ProducesResponseType<IReadOnlyList<ProductCategoryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<ProductCategoryDto>>> GetCategories(
        [FromQuery] string? languageCode = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeLanguage(languageCode ?? defaultLanguage, out var language))
            return InvalidLanguageCode();

        return Ok(await catalogService.GetCategoriesAsync(language, cancellationToken));
    }

    [HttpGet("products")]
    [ProducesResponseType<PagedResult<ProductListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ProductListItemDto>>> GetProducts(
        [FromQuery] string? languageCode = null,
        [FromQuery] string? categorySlug = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeLanguage(languageCode ?? defaultLanguage, out var language))
            return InvalidLanguageCode();

        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid pagination",
                Detail = "Page must be greater than or equal to 1 and pageSize must be between 1 and 100.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid pagination",
                Detail = "The requested page offset exceeds the supported range.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var result = await catalogService.GetProductsAsync(
            language,
            categorySlug,
            (int)offset,
            page,
            pageSize,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("products/{slug}")]
    [ProducesResponseType<ProductDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductDetailsDto>> GetProduct(
        string slug,
        [FromQuery] string? languageCode = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeLanguage(languageCode ?? defaultLanguage, out var language))
            return InvalidLanguageCode();

        var product = await catalogService.GetProductAsync(slug, language, cancellationToken);
        return product is null ? NotFound() : Ok(product);
    }

    private static bool TryNormalizeLanguage(string languageCode, out string language)
    {
        language = languageCode?.Trim().ToLowerInvariant() ?? string.Empty;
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

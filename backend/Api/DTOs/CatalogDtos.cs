namespace Api.DTOs;

public sealed record ProductCategoryDto(
    int Id,
    string UrlSlug,
    string Name,
    string Description,
    int DisplayOrder);

public sealed record ProductListItemDto(
    int Id,
    string Sku,
    string UrlSlug,
    string Name,
    string Description,
    decimal Price,
    decimal TaxPercentage,
    string SalesUnitName,
    string SalesUnitShortName,
    decimal? CoveragePerUnit,
    bool IsInStock,
    string? MainImageUrl);

public sealed record ProductDetailsDto(
    int Id,
    string Sku,
    string? Upc,
    string? Ean,
    string UrlSlug,
    string Name,
    string Description,
    decimal Price,
    decimal TaxPercentage,
    string SalesUnitName,
    string SalesUnitShortName,
    decimal? CoveragePerUnit,
    bool IsInStock,
    decimal? WeightKg,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? HeightCm,
    string CategorySlug,
    string CategoryName,
    IReadOnlyList<ProductImageDto> Images);

public sealed record ProductImageDto(
    string ImageUrl,
    string? AltText,
    bool IsMain,
    int DisplayOrder);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

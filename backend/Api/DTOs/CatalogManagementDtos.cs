using System.ComponentModel.DataAnnotations;
using Api.Constants;

namespace Api.DTOs;

public sealed class ProductCategoryTranslationInputDto
{
    [Required, RegularExpression("^[a-z]{2}(?:-[A-Z]{2})?$"), StringLength(FieldLengths.Translation.LanguageCode)]
    public string LanguageCode { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.CategoryName)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.CategoryDescription)]
    public string Description { get; set; } = string.Empty;
}

public sealed class ProductCategoryUpsertRequestDto
{
    private string urlSlug = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.UrlSlug), RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    public string UrlSlug
    {
        get => urlSlug;
        set => urlSlug = DtoNormalization.NormalizeSlug(value);
    }

    public bool IsActive { get; set; } = true;

    [Range(0, int.MaxValue)]
    public int DisplayOrder { get; set; }

    [Required, MinLength(1)]
    public List<ProductCategoryTranslationInputDto> Translations { get; set; } = [];
}

public sealed record ProductCategoryAdminDto(
    int Id,
    string UrlSlug,
    bool IsActive,
    int DisplayOrder,
    IReadOnlyList<ProductCategoryTranslationDto> Translations);

public sealed record ProductCategoryTranslationDto(
    int Id,
    string LanguageCode,
    string Name,
    string Description);

public sealed class VatRateTranslationInputDto
{
    [Required, RegularExpression("^[a-z]{2}(?:-[A-Z]{2})?$"), StringLength(FieldLengths.Translation.LanguageCode)]
    public string LanguageCode { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.VatDescription)]
    public string Description { get; set; } = string.Empty;
}

public sealed record VatRateTranslationDto(
    int Id,
    string LanguageCode,
    string Description);

public sealed class VatRateUpsertRequestDto
{
    [Range(typeof(decimal), "0", "100")]
    public decimal Percentage { get; set; }

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;

    [Required, MinLength(1)]
    public List<VatRateTranslationInputDto> Translations { get; set; } = [];
}

public sealed record VatRateDto(
    int Id,
    decimal Percentage,
    bool IsDefault,
    bool IsActive,
    IReadOnlyList<VatRateTranslationDto> Translations);

public sealed class SalesUnitTranslationInputDto
{
    [Required, RegularExpression("^[a-z]{2}(?:-[A-Z]{2})?$"), StringLength(FieldLengths.Translation.LanguageCode)]
    public string LanguageCode { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.SalesUnitName)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.SalesUnitShortName)]
    public string ShortName { get; set; } = string.Empty;
}

public sealed class SalesUnitUpsertRequestDto
{
    [Required, StringLength(FieldLengths.Catalog.SalesUnitCode), RegularExpression("^[A-Z0-9_-]+$")]
    public string Code { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [Required, MinLength(1)]
    public List<SalesUnitTranslationInputDto> Translations { get; set; } = [];
}

public sealed record SalesUnitDto(
    int Id,
    string Code,
    bool IsActive,
    IReadOnlyList<SalesUnitTranslationDto> Translations);

public sealed record SalesUnitTranslationDto(
    int Id,
    string LanguageCode,
    string Name,
    string ShortName);

public sealed class ProductTranslationInputDto
{
    [Required, RegularExpression("^[a-z]{2}(?:-[A-Z]{2})?$"), StringLength(FieldLengths.Translation.LanguageCode)]
    public string LanguageCode { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.ProductName)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;
}

public sealed record ProductTranslationDto(
    int Id,
    string LanguageCode,
    string Name,
    string Description);

public sealed class ProductImageInputDto
{
    [Required, StringLength(FieldLengths.Catalog.ImageUrl)]
    public string ImageUrl { get; set; } = string.Empty;

    [StringLength(FieldLengths.Catalog.ImageAltText)]
    public string? AltText { get; set; }

    public bool IsMain { get; set; }

    [Range(0, int.MaxValue)]
    public int DisplayOrder { get; set; }
}

public sealed class ProductUpsertRequestDto
{
    private string sku = string.Empty;
    private string urlSlug = string.Empty;

    [Required, StringLength(FieldLengths.Catalog.Sku, MinimumLength = 2), RegularExpression("^[A-Z0-9_-]{2,50}$")]
    public string Sku
    {
        get => sku;
        set => sku = DtoNormalization.NormalizeSku(value);
    }

    [StringLength(FieldLengths.Catalog.ExternalCode)]
    public string? Upc { get; set; }

    [StringLength(FieldLengths.Catalog.ExternalCode)]
    public string? Ean { get; set; }

    [StringLength(FieldLengths.Catalog.ExternalId)]
    public string? ExternalId { get; set; }

    [Required, StringLength(FieldLengths.Catalog.UrlSlug), RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    public string UrlSlug
    {
        get => urlSlug;
        set => urlSlug = DtoNormalization.NormalizeSlug(value);
    }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal Price { get; set; }

    [Range(1, int.MaxValue)]
    public int VatRateId { get; set; }

    [Range(1, int.MaxValue)]
    public int ProductCategoryId { get; set; }

    [Range(1, int.MaxValue)]
    public int SalesUnitId { get; set; }

    [Range(typeof(decimal), "0.0001", "999999.9999")]
    public decimal? CoveragePerUnit { get; set; }

    [Range(typeof(decimal), "0", "9999999.999")]
    public decimal? WeightKg { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? LengthCm { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? WidthCm { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? HeightCm { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    [Required, MinLength(1)]
    public List<ProductTranslationInputDto> Translations { get; set; } = [];

    public List<ProductImageInputDto> Images { get; set; } = [];
}

public sealed record ProductAdminDto(
    int Id,
    string Sku,
    string? Upc,
    string? Ean,
    string? ExternalId,
    string UrlSlug,
    decimal Price,
    int VatRateId,
    int ProductCategoryId,
    int SalesUnitId,
    decimal? CoveragePerUnit,
    decimal? WeightKg,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? HeightCm,
    int StockQuantity,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ProductTranslationDto> Translations,
    IReadOnlyList<ProductImageAdminDto> Images);

public sealed record ProductImageAdminDto(
    int Id,
    string ImageUrl,
    string? AltText,
    bool IsMain,
    int DisplayOrder);

namespace Api.Data;

public class ProductCategory
{
    public int Id { get; set; }
    public string UrlSlug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public ICollection<ProductCategoryTranslation> Translations { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
}

public class ProductCategoryTranslation
{
    public int Id { get; set; }
    public int ProductCategoryId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ProductCategory? ProductCategory { get; set; }
}

public class VatRate
{
    public int Id { get; set; }
    public decimal Percentage { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<VatRateTranslation> Translations { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
    public ICollection<ShippingRate> ShippingRates { get; set; } = [];
}

public class VatRateTranslation
{
    public int Id { get; set; }
    public int VatRateId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public VatRate? VatRate { get; set; }
}

public class SalesUnit
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public ICollection<SalesUnitTranslation> Translations { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
}

public class SalesUnitTranslation
{
    public int Id { get; set; }
    public int SalesUnitId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public SalesUnit? SalesUnit { get; set; }
}

public class Product
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Upc { get; set; }
    public string? Ean { get; set; }
    public string? ExternalId { get; set; }
    public string UrlSlug { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int VatRateId { get; set; }
    public VatRate? VatRate { get; set; }
    public int ProductCategoryId { get; set; }
    public ProductCategory? ProductCategory { get; set; }
    public int SalesUnitId { get; set; }
    public SalesUnit? SalesUnit { get; set; }
    public decimal? CoveragePerUnit { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? LengthCm { get; set; }
    public decimal? WidthCm { get; set; }
    public decimal? HeightCm { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<ProductTranslation> Translations { get; set; } = [];
    public ICollection<ProductImage> Images { get; set; } = [];
    public ICollection<OrderDetail> OrderDetails { get; set; } = [];
}

public class ProductTranslation
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Product? Product { get; set; }
}

public class ProductImage
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public bool IsMain { get; set; }
    public int DisplayOrder { get; set; }
    public Product? Product { get; set; }
}

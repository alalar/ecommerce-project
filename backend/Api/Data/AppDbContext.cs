using Microsoft.EntityFrameworkCore;

namespace Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ProductCategoryTranslation> ProductCategoryTranslations => Set<ProductCategoryTranslation>();
    public DbSet<VatRate> VatRates => Set<VatRate>();
    public DbSet<VatRateTranslation> VatRateTranslations => Set<VatRateTranslation>();
    public DbSet<SalesUnit> SalesUnits => Set<SalesUnit>();
    public DbSet<SalesUnitTranslation> SalesUnitTranslations => Set<SalesUnitTranslation>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductTranslation> ProductTranslations => Set<ProductTranslation>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<PaymentMethodTranslation> PaymentMethodTranslations => Set<PaymentMethodTranslation>();
    public DbSet<OrderHeader> OrderHeaders => Set<OrderHeader>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<ShippingZone> ShippingZones => Set<ShippingZone>();
    public DbSet<ShippingZoneTranslation> ShippingZoneTranslations => Set<ShippingZoneTranslation>();
    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();
    public DbSet<PaymentLog> PaymentLogs => Set<PaymentLog>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureTranslations(modelBuilder);
        ConfigureCatalog(modelBuilder);
        ConfigureOrders(modelBuilder);
        ConfigureShippingAndAdmin(modelBuilder);
    }

    private static void ConfigureTranslations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductCategoryTranslation>()
            .HasIndex(t => new { t.ProductCategoryId, t.LanguageCode }).IsUnique();
        modelBuilder.Entity<VatRateTranslation>()
            .HasIndex(t => new { t.VatRateId, t.LanguageCode }).IsUnique();
        modelBuilder.Entity<SalesUnitTranslation>()
            .HasIndex(t => new { t.SalesUnitId, t.LanguageCode }).IsUnique();
        modelBuilder.Entity<ProductTranslation>()
            .HasIndex(t => new { t.ProductId, t.LanguageCode }).IsUnique();
        modelBuilder.Entity<PaymentMethodTranslation>()
            .HasIndex(t => new { t.PaymentMethodId, t.LanguageCode }).IsUnique();
        modelBuilder.Entity<ShippingZoneTranslation>()
            .HasIndex(t => new { t.ShippingZoneId, t.LanguageCode }).IsUnique();
    }

    private static void ConfigureCatalog(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductCategory>(entity =>
        {
            entity.Property(x => x.UrlSlug).HasMaxLength(150).IsRequired();
            entity.HasIndex(x => x.UrlSlug).IsUnique();
            entity.Property(x => x.DisplayOrder).HasDefaultValue(0);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.ProductCategory)
                .HasForeignKey(x => x.ProductCategoryId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VatRate>(entity =>
        {
            entity.Property(x => x.Percentage).HasPrecision(5, 2).IsRequired();
            entity.Property(x => x.IsDefault).HasDefaultValue(false);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.VatRate)
                .HasForeignKey(x => x.VatRateId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SalesUnit>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.SalesUnit)
                .HasForeignKey(x => x.SalesUnitId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.Property(x => x.Sku).HasMaxLength(50).IsRequired();
            entity.HasIndex(x => x.Sku).IsUnique();
            entity.Property(x => x.UrlSlug).HasMaxLength(150).IsRequired();
            entity.HasIndex(x => x.UrlSlug).IsUnique();
            entity.Property(x => x.Price).HasPrecision(18, 2).IsRequired();
            entity.Property(x => x.CoveragePerUnit).HasPrecision(10, 4);
            entity.Property(x => x.WeightKg).HasPrecision(10, 3);
            entity.Property(x => x.LengthCm).HasPrecision(10, 2);
            entity.Property(x => x.WidthCm).HasPrecision(10, 2);
            entity.Property(x => x.HeightCm).HasPrecision(10, 2);
            entity.Property(x => x.StockQuantity).HasDefaultValue(0);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.Product)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Images).WithOne(x => x.Product)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductImage>(entity =>
        {
            entity.Property(x => x.ImageUrl).HasMaxLength(500).IsRequired();
            entity.Property(x => x.AltText).HasMaxLength(200);
            entity.Property(x => x.IsMain).HasDefaultValue(false);
            entity.Property(x => x.DisplayOrder).HasDefaultValue(0);
        });

        ConfigureTranslationLengths(modelBuilder);
    }

    private static void ConfigureTranslationLengths(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductCategoryTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
        });
        modelBuilder.Entity<VatRateTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            e.Property(x => x.Description).HasMaxLength(150).IsRequired();
        });
        modelBuilder.Entity<SalesUnitTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.Property(x => x.ShortName).HasMaxLength(15).IsRequired();
        });
        modelBuilder.Entity<ProductTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).IsRequired();
        });
    }

    private static void ConfigureOrders(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PaymentMethod>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.DisplayOrder).HasDefaultValue(0);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.PaymentMethod)
                .HasForeignKey(x => x.PaymentMethodId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PaymentMethodTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(250);
        });

        modelBuilder.Entity<OrderHeader>(entity =>
        {
            entity.Property(x => x.OrderNumber).HasMaxLength(10).IsRequired();
            entity.HasIndex(x => x.OrderNumber).IsUnique();
            entity.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            entity.Property(x => x.OrderStatus).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).HasDefaultValue("EUR");
            entity.Property(x => x.TotalNet).HasPrecision(18, 2);
            entity.Property(x => x.TotalTax).HasPrecision(18, 2);
            entity.Property(x => x.Total).HasPrecision(18, 2);
            entity.Property(x => x.TotalWeightKg).HasPrecision(10, 3).HasDefaultValue(0);
            entity.Property(x => x.TotalSizeM2).HasPrecision(10, 4).HasDefaultValue(0);
            entity.Property(x => x.ShippingTotalNet).HasPrecision(18, 2).HasDefaultValue(0);
            entity.Property(x => x.ShippingTotalTax).HasPrecision(18, 2).HasDefaultValue(0);
            entity.Property(x => x.ShippingTotal).HasPrecision(18, 2).HasDefaultValue(0);

            entity.OwnsOne(x => x.Customer, owned =>
            {
                owned.Property(x => x.FullNameOrCompany).HasMaxLength(150).IsRequired();
                owned.Property(x => x.FirstName).HasMaxLength(100);
                owned.Property(x => x.LastName).HasMaxLength(100);
                owned.Property(x => x.VatNumber).HasMaxLength(30).IsRequired();
                owned.Property(x => x.Email).HasMaxLength(150).IsRequired();
                owned.Property(x => x.Email2).HasMaxLength(150);
                owned.Property(x => x.Phone).HasMaxLength(30).IsRequired();
                owned.Property(x => x.Phone2).HasMaxLength(30);
            });
            entity.OwnsOne(x => x.Invoice, owned =>
            {
                owned.Property(x => x.FullNameOrCompany).HasMaxLength(150).IsRequired();
                owned.Property(x => x.FirstName).HasMaxLength(100);
                owned.Property(x => x.LastName).HasMaxLength(100);
                owned.Property(x => x.VatNumber).HasMaxLength(30).IsRequired();
                owned.Property(x => x.Email).HasMaxLength(150).IsRequired();
                owned.Property(x => x.Email2).HasMaxLength(150);
                owned.Property(x => x.Phone).HasMaxLength(30).IsRequired();
                owned.Property(x => x.Phone2).HasMaxLength(30);
            });
            entity.Navigation(o => o.Invoice).IsRequired(false);

            entity.OwnsOne(x => x.ContactAddress, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(200).IsRequired();
                owned.Property(x => x.City).HasMaxLength(100).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(20).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(100).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(2).HasDefaultValue("ES");
            });
            entity.Navigation(o => o.ContactAddress).IsRequired(false);

            entity.OwnsOne(x => x.InvoiceAddress, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(200).IsRequired();
                owned.Property(x => x.City).HasMaxLength(100).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(20).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(100).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(2).HasDefaultValue("ES");
            });
            entity.OwnsOne(x => x.DeliveryAddress, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(200).IsRequired();
                owned.Property(x => x.City).HasMaxLength(100).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(20).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(100).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(2).HasDefaultValue("ES");
            });

            entity.HasMany(x => x.Details).WithOne(x => x.OrderHeader)
                .HasForeignKey(x => x.OrderHeaderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderDetail>(entity =>
        {
            entity.Property(x => x.ProductSku).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.TaxPercentage).HasPrecision(5, 2);
            entity.Property(x => x.TotalNet).HasPrecision(18, 2);
            entity.Property(x => x.TotalTax).HasPrecision(18, 2);
            entity.Property(x => x.Total).HasPrecision(18, 2);
            entity.Property(x => x.TotalWeightKg).HasPrecision(10, 3).HasDefaultValue(0);
            entity.Property(x => x.TotalSizeM2).HasPrecision(10, 4).HasDefaultValue(0);
        });
    }

    private static void ConfigureShippingAndAdmin(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ShippingZone>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.CountryCodes).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PostalCodePrefixes).HasMaxLength(250);
            entity.Property(x => x.FreeShippingThreshold).HasPrecision(18, 2);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.ShippingZone)
                .HasForeignKey(x => x.ShippingZoneId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Rates).WithOne(x => x.ShippingZone)
                .HasForeignKey(x => x.ShippingZoneId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShippingZoneTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(5).IsRequired();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.EstimatedDeliveryText).HasMaxLength(100);
        });

        modelBuilder.Entity<ShippingRate>(entity =>
        {
            entity.Property(x => x.MinWeightKg).HasPrecision(10, 3);
            entity.Property(x => x.MaxWeightKg).HasPrecision(10, 3);
            entity.Property(x => x.Price).HasPrecision(18, 2);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<PaymentLog>(entity =>
        {
            entity.Property(x => x.OrderNumber).HasMaxLength(10);
            entity.Property(x => x.PaymentGateway).HasMaxLength(20).IsRequired();
            entity.Property(x => x.EventType).HasMaxLength(50).IsRequired();
            entity.Property(x => x.GatewayResponseCode).HasMaxLength(50);
            entity.Property(x => x.RawPayload).IsRequired();
            entity.HasOne(x => x.OrderHeader).WithMany(x => x.PaymentLogs)
                .HasForeignKey(x => x.OrderHeaderId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AdminUser>(entity =>
        {
            entity.Property(x => x.Email).HasMaxLength(150).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(30).HasDefaultValue("Admin");
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });
    }
}

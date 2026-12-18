using Api.Constants;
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
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<PaymentMethodTranslation> PaymentMethodTranslations => Set<PaymentMethodTranslation>();
    public DbSet<OrderHeader> OrderHeaders => Set<OrderHeader>();
    public DbSet<OrderNumberCounter> OrderNumberCounters => Set<OrderNumberCounter>();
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
        ConfigureCustomers(modelBuilder);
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
            entity.Property(x => x.UrlSlug).HasMaxLength(FieldLengths.Catalog.UrlSlug).IsRequired();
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
            entity.Property(x => x.Code).HasMaxLength(FieldLengths.Catalog.SalesUnitCode).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.SalesUnit)
                .HasForeignKey(x => x.SalesUnitId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.Property(x => x.Sku).HasMaxLength(FieldLengths.Catalog.Sku).IsRequired();
            entity.HasIndex(x => x.Sku).IsUnique();
            entity.Property(x => x.UrlSlug).HasMaxLength(FieldLengths.Catalog.UrlSlug).IsRequired();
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
            entity.Property(x => x.ImageUrl).HasMaxLength(FieldLengths.Catalog.ImageUrl).IsRequired();
            entity.Property(x => x.AltText).HasMaxLength(FieldLengths.Catalog.ImageAltText);
            entity.Property(x => x.IsMain).HasDefaultValue(false);
            entity.Property(x => x.DisplayOrder).HasDefaultValue(0);
        });

        ConfigureTranslationLengths(modelBuilder);
    }

    private static void ConfigureTranslationLengths(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductCategoryTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            e.Property(x => x.Name).HasMaxLength(FieldLengths.Catalog.CategoryName).IsRequired();
            e.Property(x => x.Description).HasMaxLength(FieldLengths.Catalog.CategoryDescription).IsRequired();
        });
        modelBuilder.Entity<VatRateTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            e.Property(x => x.Description).HasMaxLength(FieldLengths.Catalog.VatDescription).IsRequired();
        });
        modelBuilder.Entity<SalesUnitTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            e.Property(x => x.Name).HasMaxLength(FieldLengths.Catalog.SalesUnitName).IsRequired();
            e.Property(x => x.ShortName).HasMaxLength(FieldLengths.Catalog.SalesUnitShortName).IsRequired();
        });
        modelBuilder.Entity<ProductTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            e.Property(x => x.Name).HasMaxLength(FieldLengths.Catalog.ProductName).IsRequired();
            e.Property(x => x.Description).IsRequired();
        });
    }

    private static void ConfigureOrders(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderNumberCounter>(entity =>
        {
            entity.HasKey(counter => counter.Year);
            entity.Property(counter => counter.LastSequence).IsRequired();
        });

        modelBuilder.Entity<PaymentMethod>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(FieldLengths.Payment.MethodCode).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.DisplayOrder).HasDefaultValue(0);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.PaymentMethod)
                .HasForeignKey(x => x.PaymentMethodId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PaymentMethodTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            e.Property(x => x.Name).HasMaxLength(FieldLengths.Payment.MethodName).IsRequired();
            e.Property(x => x.Description).HasMaxLength(FieldLengths.Payment.MethodDescription);
        });

        modelBuilder.Entity<OrderHeader>(entity =>
        {
            entity.Property(x => x.OrderNumber).HasMaxLength(FieldLengths.Order.Number).IsRequired();
            entity.HasIndex(x => x.OrderNumber).IsUnique();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(FieldLengths.Customer.IdempotencyKey);
            entity.Property(x => x.RequestHash).HasMaxLength(FieldLengths.Customer.RequestHash);
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            entity.Property(x => x.OrderStatus).HasMaxLength(FieldLengths.Order.Status).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(FieldLengths.Order.Currency).IsRequired();
            entity.Property(x => x.PaymentReviewRequired).HasDefaultValue(false);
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
                owned.Property(x => x.FullNameOrCompany).HasMaxLength(FieldLengths.Contact.FullNameOrCompany).IsRequired();
                owned.Property(x => x.FirstName).HasMaxLength(FieldLengths.Contact.PersonName);
                owned.Property(x => x.LastName).HasMaxLength(FieldLengths.Contact.PersonName);
                owned.Property(x => x.VatNumber).HasMaxLength(FieldLengths.Contact.VatNumber);
                owned.Property(x => x.Email).HasMaxLength(FieldLengths.Contact.Email).IsRequired();
                owned.Property(x => x.Email2).HasMaxLength(FieldLengths.Contact.Email);
                owned.Property(x => x.Phone).HasMaxLength(FieldLengths.Contact.Phone);
                owned.Property(x => x.Phone2).HasMaxLength(FieldLengths.Contact.Phone);
            });
            entity.OwnsOne(x => x.Invoice, owned =>
            {
                owned.Property(x => x.FullNameOrCompany).HasMaxLength(FieldLengths.Contact.FullNameOrCompany).IsRequired();
                owned.Property(x => x.FirstName).HasMaxLength(FieldLengths.Contact.PersonName);
                owned.Property(x => x.LastName).HasMaxLength(FieldLengths.Contact.PersonName);
                owned.Property(x => x.VatNumber).HasMaxLength(FieldLengths.Contact.VatNumber);
                owned.Property(x => x.Email).HasMaxLength(FieldLengths.Contact.Email).IsRequired();
                owned.Property(x => x.Email2).HasMaxLength(FieldLengths.Contact.Email);
                owned.Property(x => x.Phone).HasMaxLength(FieldLengths.Contact.Phone);
                owned.Property(x => x.Phone2).HasMaxLength(FieldLengths.Contact.Phone);
            });
            entity.Navigation(o => o.Invoice).IsRequired(false);

            entity.OwnsOne(x => x.ContactAddress, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(FieldLengths.Address.Street).IsRequired();
                owned.Property(x => x.City).HasMaxLength(FieldLengths.Address.City).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(FieldLengths.Address.PostalCode).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(FieldLengths.Address.Province).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(FieldLengths.Address.CountryCode).HasDefaultValue("ES");
            });
            entity.Navigation(o => o.ContactAddress).IsRequired(false);

            entity.OwnsOne(x => x.InvoiceAddress, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(FieldLengths.Address.Street).IsRequired();
                owned.Property(x => x.City).HasMaxLength(FieldLengths.Address.City).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(FieldLengths.Address.PostalCode).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(FieldLengths.Address.Province).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(FieldLengths.Address.CountryCode).HasDefaultValue("ES");
            });
            entity.OwnsOne(x => x.DeliveryAddress, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(FieldLengths.Address.Street).IsRequired();
                owned.Property(x => x.City).HasMaxLength(FieldLengths.Address.City).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(FieldLengths.Address.PostalCode).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(FieldLengths.Address.Province).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(FieldLengths.Address.CountryCode).HasDefaultValue("ES");
            });

            entity.HasMany(x => x.Details).WithOne(x => x.OrderHeader)
                .HasForeignKey(x => x.OrderHeaderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderDetail>(entity =>
        {
            entity.Property(x => x.ProductSku).HasMaxLength(FieldLengths.Catalog.Sku).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(FieldLengths.Order.ProductName).IsRequired();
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
            entity.Property(x => x.Code).HasMaxLength(FieldLengths.Shipping.ZoneCode).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.CountryCodes).HasMaxLength(FieldLengths.Shipping.CountryCodes).IsRequired();
            entity.Property(x => x.PostalCodePrefixes).HasMaxLength(FieldLengths.Shipping.PostalCodePrefixes);
            entity.Property(x => x.FreeShippingThreshold).HasPrecision(18, 2);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasMany(x => x.Translations).WithOne(x => x.ShippingZone)
                .HasForeignKey(x => x.ShippingZoneId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Rates).WithOne(x => x.ShippingZone)
                .HasForeignKey(x => x.ShippingZoneId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShippingZoneTranslation>(e =>
        {
            e.Property(x => x.LanguageCode).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            e.Property(x => x.Name).HasMaxLength(FieldLengths.Shipping.Name).IsRequired();
            e.Property(x => x.EstimatedDeliveryText).HasMaxLength(FieldLengths.Shipping.EstimatedDeliveryText);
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
            entity.Property(x => x.OrderNumber).HasMaxLength(FieldLengths.Order.Number);
            entity.Property(x => x.PaymentGateway).HasMaxLength(FieldLengths.Payment.Gateway).IsRequired();
            entity.Property(x => x.GatewayEventId).HasMaxLength(FieldLengths.Payment.GatewayEventId);
            entity.Property(x => x.PaymentAttemptKey).HasMaxLength(FieldLengths.Payment.AttemptKey);
            entity.Property(x => x.PaymentOperationId).HasMaxLength(FieldLengths.Payment.OperationId);
            entity.Property(x => x.ProviderOrderId).HasMaxLength(FieldLengths.Payment.ProviderOrderId);
            entity.Property(x => x.EventType).HasMaxLength(FieldLengths.Payment.EventType).IsRequired();
            entity.Property(x => x.GatewayResponseCode).HasMaxLength(FieldLengths.Payment.ResponseCode);
            entity.Property(x => x.RawPayload).IsRequired();
            entity.HasIndex(x => new { x.PaymentGateway, x.GatewayEventId }).IsUnique();
            entity.HasIndex(x => new { x.PaymentGateway, x.PaymentAttemptKey }).IsUnique();
            entity.HasIndex(x => new { x.PaymentGateway, x.PaymentOperationId }).IsUnique();
            entity.HasIndex(x => new { x.OrderHeaderId, x.PaymentGateway, x.PaymentOperationId });
            entity.HasIndex(x => new { x.OrderHeaderId, x.PaymentGateway, x.ProviderOrderId });
            entity.HasIndex(x => new { x.OrderHeaderId, x.PaymentGateway, x.PaymentAttemptNumber });
            entity.HasOne(x => x.OrderHeader).WithMany(x => x.PaymentLogs)
                .HasForeignKey(x => x.OrderHeaderId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AdminUser>(entity =>
        {
            entity.Property(x => x.Email).HasMaxLength(FieldLengths.Contact.Email).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.PasswordHash).HasMaxLength(FieldLengths.Admin.PasswordHash).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(FieldLengths.Admin.FullName).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(FieldLengths.Admin.Role).HasDefaultValue("Admin");
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });
    }

    private static void ConfigureCustomers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.Property(x => x.Email).HasMaxLength(FieldLengths.Contact.Email).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.PasswordHash).HasMaxLength(FieldLengths.Customer.PasswordHash).IsRequired();
            entity.Property(x => x.PreferredLanguage).HasMaxLength(FieldLengths.Translation.LanguageCode).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.OwnsOne(x => x.FiscalInfo, owned =>
            {
                owned.Property(x => x.FullNameOrCompany).HasMaxLength(FieldLengths.Contact.FullNameOrCompany).IsRequired();
                owned.Property(x => x.FirstName).HasMaxLength(FieldLengths.Contact.PersonName);
                owned.Property(x => x.LastName).HasMaxLength(FieldLengths.Contact.PersonName);
                owned.Property(x => x.VatNumber).HasMaxLength(FieldLengths.Contact.VatNumber);
                owned.Property(x => x.Email).HasMaxLength(FieldLengths.Contact.Email).IsRequired();
                owned.Property(x => x.Email2).HasMaxLength(FieldLengths.Contact.Email);
                owned.Property(x => x.Phone).HasMaxLength(FieldLengths.Contact.Phone);
                owned.Property(x => x.Phone2).HasMaxLength(FieldLengths.Contact.Phone);
            });
            entity.Navigation(x => x.FiscalInfo).IsRequired();
            entity.HasMany(x => x.Addresses).WithOne(x => x.Customer)
                .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Orders).WithOne(x => x.RegisteredCustomer)
                .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CustomerAddress>(entity =>
        {
            entity.Property(x => x.Alias).HasMaxLength(FieldLengths.Customer.AddressAlias).IsRequired();
            entity.Property(x => x.IsDefaultDelivery).HasDefaultValue(false);
            entity.Property(x => x.IsDefaultInvoice).HasDefaultValue(false);
            entity.OwnsOne(x => x.Address, owned =>
            {
                owned.Property(x => x.Street).HasMaxLength(FieldLengths.Address.Street).IsRequired();
                owned.Property(x => x.City).HasMaxLength(FieldLengths.Address.City).IsRequired();
                owned.Property(x => x.PostalCode).HasMaxLength(FieldLengths.Address.PostalCode).IsRequired();
                owned.Property(x => x.Province).HasMaxLength(FieldLengths.Address.Province).IsRequired();
                owned.Property(x => x.CountryCode).HasMaxLength(FieldLengths.Address.CountryCode).HasDefaultValue("ES").IsRequired();
            });
            entity.Navigation(x => x.Address).IsRequired();
        });
    }
}

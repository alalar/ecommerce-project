using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Api.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await context.Database.MigrateAsync();

        var vat21 = await EnsureVatRate(context, 21m, true, "IVA estándar", "Standard VAT");
        var vat10 = await EnsureVatRate(context, 10m, false, "IVA reducido", "Reduced VAT");

        var box = await EnsureSalesUnit(context, "BOX", "Caja", "cja.", "Box", "box");
        var m2 = await EnsureSalesUnit(context, "M2", "Metro cuadrado", "m²", "Square metre", "m²");

        var category = await context.ProductCategories
            .Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.UrlSlug == "tarimas-madera");
        if (category is null)
        {
            category = new ProductCategory
            {
                UrlSlug = "tarimas-madera",
                IsActive = true,
                DisplayOrder = 1,
                Translations =
                [
                    new ProductCategoryTranslation { LanguageCode = "es", Name = "Tarimas de madera", Description = "Tarimas y suelos de madera natural" },
                    new ProductCategoryTranslation { LanguageCode = "en", Name = "Wood flooring", Description = "Natural wood flooring and platforms" }
                ]
            };
            context.ProductCategories.Add(category);
            await context.SaveChangesAsync();
        }

        await EnsurePaymentMethod(context, "REDSYS", 1, "Tarjeta Redsys", "Pago seguro con tarjeta", "Redsys Card", "Secure card payment");
        await EnsurePaymentMethod(context, "PAYPAL", 2, "PayPal", "Pago con PayPal", "PayPal", "Payment with PayPal");

        await EnsureShippingZone(context, vat21, "ES_PENINSULA", "ES", null,
            "Península", "3-5 días laborables", "Peninsula", "3-5 working days");
        await EnsureShippingZone(context, vat21, "ES_BALEARES", "ES", "07",
            "Baleares", "5-7 días laborables", "Balearic Islands", "5-7 working days");

        await EnsureProduct(context, vat21, category, box,
            "TRM-ROB-001", "tarima-roble-natural", 49.95m, 2.400m, 1.920m,
            "Tarima de roble natural", "Tarima de roble natural de alta calidad.",
            "Natural oak flooring", "High-quality natural oak flooring.");
        await EnsureProduct(context, vat10, category, m2,
            "TRM-PIN-002", "tarima-pino-tratado", 29.95m, 1.800m, 2.400m,
            "Tarima de pino tratado", "Tarima de pino tratada para interior y exterior.",
            "Treated pine flooring", "Treated pine flooring for indoor and outdoor use.");

        await EnsureAdminUser(context, configuration);
    }

    private static async Task<VatRate> EnsureVatRate(AppDbContext context, decimal percentage, bool isDefault,
        string descriptionEs, string descriptionEn)
    {
        var item = await context.VatRates.Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Percentage == percentage);
        if (item is null)
        {
            item = new VatRate
            {
                Percentage = percentage,
                IsDefault = isDefault,
                IsActive = true,
                Translations =
                [
                    new VatRateTranslation { LanguageCode = "es", Description = descriptionEs },
                    new VatRateTranslation { LanguageCode = "en", Description = descriptionEn }
                ]
            };
            context.VatRates.Add(item);
            await context.SaveChangesAsync();
        }
        else if (isDefault)
        {
            foreach (var rate in await context.VatRates.ToListAsync())
                rate.IsDefault = rate.Id == item.Id;
            await context.SaveChangesAsync();
        }
        return item;
    }

    private static async Task<SalesUnit> EnsureSalesUnit(AppDbContext context, string code,
        string nameEs, string shortEs, string nameEn, string shortEn)
    {
        var item = await context.SalesUnits.Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Code == code);
        if (item is null)
        {
            item = new SalesUnit
            {
                Code = code,
                IsActive = true,
                Translations =
                [
                    new SalesUnitTranslation { LanguageCode = "es", Name = nameEs, ShortName = shortEs },
                    new SalesUnitTranslation { LanguageCode = "en", Name = nameEn, ShortName = shortEn }
                ]
            };
            context.SalesUnits.Add(item);
            await context.SaveChangesAsync();
        }
        return item;
    }

    private static async Task EnsurePaymentMethod(AppDbContext context, string code, int displayOrder,
        string nameEs, string descriptionEs, string nameEn, string descriptionEn)
    {
        var item = await context.PaymentMethods.Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Code == code);
        if (item is not null) return;

        context.PaymentMethods.Add(new PaymentMethod
        {
            Code = code,
            IsActive = true,
            DisplayOrder = displayOrder,
            Translations =
            [
                new PaymentMethodTranslation { LanguageCode = "es", Name = nameEs, Description = descriptionEs },
                new PaymentMethodTranslation { LanguageCode = "en", Name = nameEn, Description = descriptionEn }
            ]
        });
        await context.SaveChangesAsync();
    }

    private static async Task EnsureShippingZone(AppDbContext context, VatRate vatRate,
        string code, string countryCodes, string? prefixes,
        string nameEs, string deliveryEs, string nameEn, string deliveryEn)
    {
        var zone = await context.ShippingZones.Include(x => x.Rates).Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Code == code);
        if (zone is null)
        {
            zone = new ShippingZone
            {
                Code = code,
                CountryCodes = countryCodes,
                PostalCodePrefixes = prefixes,
                FreeShippingThreshold = code == "ES_PENINSULA" ? 100m : 150m,
                IsActive = true,
                Translations =
                [
                    new ShippingZoneTranslation { LanguageCode = "es", Name = nameEs, EstimatedDeliveryText = deliveryEs },
                    new ShippingZoneTranslation { LanguageCode = "en", Name = nameEn, EstimatedDeliveryText = deliveryEn }
                ]
            };
            context.ShippingZones.Add(zone);
            await context.SaveChangesAsync();
        }

        if (!await context.ShippingRates.AnyAsync(x => x.ShippingZoneId == zone.Id))
        {
            context.ShippingRates.AddRange(
                new ShippingRate { ShippingZoneId = zone.Id, MinWeightKg = 0m, MaxWeightKg = 25m, Price = 6.95m, VatRateId = vatRate.Id, IsActive = true },
                new ShippingRate { ShippingZoneId = zone.Id, MinWeightKg = 25m, MaxWeightKg = 50m, Price = 12.95m, VatRateId = vatRate.Id, IsActive = true });
            await context.SaveChangesAsync();
        }
    }

    private static async Task EnsureProduct(AppDbContext context, VatRate vatRate, ProductCategory category,
        SalesUnit unit, string sku, string slug, decimal price, decimal weight, decimal coverage,
        string nameEs, string descriptionEs, string nameEn, string descriptionEn)
    {
        if (await context.Products.AnyAsync(x => x.Sku == sku)) return;

        context.Products.Add(new Product
        {
            Sku = sku,
            UrlSlug = slug,
            Price = price,
            VatRateId = vatRate.Id,
            ProductCategoryId = category.Id,
            SalesUnitId = unit.Id,
            CoveragePerUnit = coverage,
            WeightKg = weight,
            StockQuantity = 100,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            Translations =
            [
                new ProductTranslation { LanguageCode = "es", Name = nameEs, Description = descriptionEs },
                new ProductTranslation { LanguageCode = "en", Name = nameEn, Description = descriptionEn }
            ]
        });
        await context.SaveChangesAsync();
    }

    private static async Task EnsureAdminUser(AppDbContext context, IConfiguration configuration)
    {
        var email = configuration["AdminSeed:Email"];
        var password = configuration["AdminSeed:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            if (!string.IsNullOrWhiteSpace(email) || !string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("AdminSeed:Email and AdminSeed:Password must be configured together.");

            if (await context.AdminUsers.AnyAsync())
                return;

            throw new InvalidOperationException(
                "AdminSeed:Email and AdminSeed:Password are required to create the initial administrator.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var admin = await context.AdminUsers.FirstOrDefaultAsync(x => x.Email == normalizedEmail);
        if (admin is not null) return;

        var hasher = new PasswordHasher<AdminUser>();
        var user = new AdminUser
        {
            Email = normalizedEmail,
            FullName = "Super Administrador",
            Role = "SuperAdmin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        context.AdminUsers.Add(user);
        await context.SaveChangesAsync();
    }
}

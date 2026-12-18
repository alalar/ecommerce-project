namespace Api.Data;

public class ShippingZone
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string CountryCodes { get; set; } = string.Empty;
    public string? PostalCodePrefixes { get; set; }
    public decimal? FreeShippingThreshold { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<ShippingZoneTranslation> Translations { get; set; } = [];
    public ICollection<ShippingRate> Rates { get; set; } = [];
    public ICollection<OrderHeader> Orders { get; set; } = [];
}

public class ShippingZoneTranslation
{
    public int Id { get; set; }
    public int ShippingZoneId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? EstimatedDeliveryText { get; set; }
    public ShippingZone? ShippingZone { get; set; }
}

public class ShippingRate
{
    public int Id { get; set; }
    public int ShippingZoneId { get; set; }
    public ShippingZone? ShippingZone { get; set; }
    public decimal MinWeightKg { get; set; }
    public decimal MaxWeightKg { get; set; }
    public decimal Price { get; set; }
    public int VatRateId { get; set; }
    public VatRate? VatRate { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PaymentLog
{
    public int Id { get; set; }
    public int? OrderHeaderId { get; set; }
    public OrderHeader? OrderHeader { get; set; }
    public string? OrderNumber { get; set; }
    public string PaymentGateway { get; set; } = string.Empty;
    public string? GatewayEventId { get; set; }
    public string? PaymentAttemptKey { get; set; }
    public int? PaymentAttemptNumber { get; set; }
    public string? PaymentOperationId { get; set; }
    public string? ProviderOrderId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? GatewayResponseCode { get; set; }
    public bool IsSuccess { get; set; }
    public string RawPayload { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AdminUser
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "Admin";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}

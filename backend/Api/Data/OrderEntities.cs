namespace Api.Data;

public class PaymentMethod
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public ICollection<PaymentMethodTranslation> Translations { get; set; } = [];
    public ICollection<OrderHeader> Orders { get; set; } = [];
}

public class PaymentMethodTranslation
{
    public int Id { get; set; }
    public int PaymentMethodId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
}

public class OrderHeader
{
    public int Id { get; set; }
    public int? CustomerId { get; set; }
    public Customer? RegisteredCustomer { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public string? RequestHash { get; set; }
    public DateTime? ReservationExpiresAtUtc { get; set; }
    public bool PaymentReviewRequired { get; set; }
    public string? ExternalId { get; set; }
    public string? ExternalId2 { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;
    public DateTime? DeliveryDate { get; set; }
    public string OrderStatus { get; set; } = "PendingPayment";
    public string LanguageCode { get; set; } = string.Empty;
    public FiscalContactInfo Customer { get; set; } = new();
    public FiscalContactInfo? Invoice { get; set; }
    public AddressInfo? ContactAddress { get; set; }
    public AddressInfo InvoiceAddress { get; set; } = new();
    public AddressInfo DeliveryAddress { get; set; } = new();
    public int PaymentMethodId { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
    public string? PaymentTransactionId { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal TotalNet { get; set; }
    public decimal TotalTax { get; set; }
    public decimal Total { get; set; }
    public decimal TotalWeightKg { get; set; }
    public decimal TotalSizeM2 { get; set; }
    public int? ShippingZoneId { get; set; }
    public ShippingZone? ShippingZone { get; set; }
    public decimal ShippingTotalNet { get; set; }
    public decimal ShippingTotalTax { get; set; }
    public decimal ShippingTotal { get; set; }
    public ICollection<OrderDetail> Details { get; set; } = [];
    public ICollection<PaymentLog> PaymentLogs { get; set; } = [];
}

public class OrderNumberCounter
{
    public int Year { get; set; }
    public long LastSequence { get; set; }
}

public class OrderDetail
{
    public int Id { get; set; }
    public int OrderHeaderId { get; set; }
    public OrderHeader? OrderHeader { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxPercentage { get; set; }
    public decimal TotalNet { get; set; }
    public decimal TotalTax { get; set; }
    public decimal Total { get; set; }
    public decimal TotalWeightKg { get; set; }
    public decimal TotalSizeM2 { get; set; }
}

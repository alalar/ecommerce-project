using System.ComponentModel.DataAnnotations;
using Api.Constants;

namespace Api.DTOs;

public sealed class OrderLineRequestDto
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

/// <summary>Contains the customer snapshot, delivery details, and product quantities for checkout.</summary>
public sealed class CreateOrderRequestDto : IValidatableObject
{
    [Required]
    public FiscalContactDto Customer { get; set; } = new();

    public FiscalContactDto? Invoice { get; set; }
    public AddressDto? ContactAddress { get; set; }

    [Required]
    public AddressDto InvoiceAddress { get; set; } = new();

    [Required]
    public AddressDto DeliveryAddress { get; set; } = new();

    [Range(1, int.MaxValue)]
    public int PaymentMethodId { get; set; }

    [Required, RegularExpression("^(es|en)$")]
    public string LanguageCode { get; set; } = "es";

    [Required, MinLength(1)]
    public List<OrderLineRequestDto> Lines { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var buyerCountry = InvoiceAddress.CountryCode;
        foreach (var result in Customer.ValidateForCountry(buyerCountry))
            yield return result;

        if (Invoice is not null)
        {
            foreach (var result in Invoice.ValidateForCountry(InvoiceAddress.CountryCode))
                yield return result;
        }

        if (Lines.Select(line => line.ProductId).Distinct().Count() != Lines.Count)
            yield return new ValidationResult("Each product may only appear once in the order lines.", [nameof(Lines)]);
    }
}

public sealed record OrderLineDto(
    int ProductId,
    string ProductSku,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal TaxPercentage,
    decimal TotalNet,
    decimal TotalTax,
    decimal Total,
    decimal TotalWeightKg,
    decimal TotalSizeM2);

public sealed record OrderSummaryDto(
    int Id,
    string OrderNumber,
    DateTimeOffset OrderDateUtc,
    string OrderStatus,
    string Currency,
    decimal Total,
    string PaymentMethodCode);

/// <summary>Represents an order returned by the API.</summary>
public sealed record OrderDetailsDto(
    int Id,
    int? CustomerId,
    string OrderNumber,
    string? ExternalId,
    string? ExternalId2,
    DateTimeOffset OrderDateUtc,
    DateTimeOffset? DeliveryDateUtc,
    string OrderStatus,
    string LanguageCode,
    FiscalContactDto Customer,
    FiscalContactDto? Invoice,
    AddressDto? ContactAddress,
    AddressDto InvoiceAddress,
    AddressDto DeliveryAddress,
    string PaymentMethodCode,
    string? PaymentTransactionId,
    string Currency,
    decimal TotalNet,
    decimal TotalTax,
    decimal Total,
    decimal TotalWeightKg,
    decimal TotalSizeM2,
    int? ShippingZoneId,
    decimal ShippingTotalNet,
    decimal ShippingTotalTax,
    decimal ShippingTotal,
    bool PaymentReviewRequired,
    IReadOnlyList<OrderLineDto> Lines);

public sealed class UpdateOrderStatusRequestDto
{
    [Required]
    [StringLength(FieldLengths.Order.Status)]
    [RegularExpression("^(PendingPayment|Paid|Processing|Shipped|Delivered|Cancelled)$")]
    public string OrderStatus { get; set; } = string.Empty;

    public DateTimeOffset? DeliveryDateUtc { get; set; }
}

public sealed class OrderSearchRequestDto
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 25;

    [StringLength(FieldLengths.Order.Status)]
    public string? OrderStatus { get; set; }

    [StringLength(FieldLengths.Order.Number)]
    public string? OrderNumber { get; set; }

    [EmailAddress, StringLength(FieldLengths.Contact.Email)]
    public string? CustomerEmail { get; set; }
    public DateTimeOffset? FromUtc { get; set; }
    public DateTimeOffset? ToUtc { get; set; }
}

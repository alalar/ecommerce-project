using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Api.Constants;

namespace Api.DTOs;

public sealed class PaymentMethodTranslationInputDto
{
    [Required, RegularExpression("^[a-z]{2}(?:-[A-Z]{2})?$"), StringLength(FieldLengths.Translation.LanguageCode)]
    public string LanguageCode { get; set; } = string.Empty;

    [Required, StringLength(FieldLengths.Payment.MethodName)]
    public string Name { get; set; } = string.Empty;

    [StringLength(FieldLengths.Payment.MethodDescription)]
    public string? Description { get; set; }
}

public sealed class PaymentMethodUpsertRequestDto
{
    [Required, StringLength(FieldLengths.Payment.MethodCode), RegularExpression("^[A-Z0-9_-]+$")]
    public string Code { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [Range(0, int.MaxValue)]
    public int DisplayOrder { get; set; }

    [Required, MinLength(1)]
    public List<PaymentMethodTranslationInputDto> Translations { get; set; } = [];
}

public sealed record PaymentMethodDto(
    int Id,
    string Code,
    bool IsActive,
    int DisplayOrder,
    IReadOnlyList<PaymentMethodTranslationDto> Translations);

public sealed record PublicPaymentMethodDto(
    int Id,
    string Code,
    string Name,
    string Description,
    int DisplayOrder);

public sealed record PaymentMethodTranslationDto(
    int Id,
    string LanguageCode,
    string Name,
    string Description);

/// <summary>Identifies the order and gateway to use when starting a payment.</summary>
public sealed record InitiatePaymentRequestDto
{
    [Required, StringLength(FieldLengths.Order.Number, MinimumLength = FieldLengths.Order.Number)]
    public string OrderNumber { get; init; } = string.Empty;

    [Required, RegularExpression("^(REDSYS|PAYPAL)$")]
    public string PaymentGateway { get; init; } = string.Empty;
}

/// <summary>Contains the payment provider details needed to continue checkout.</summary>
public sealed record InitiatePaymentResponseDto(
    string PaymentGateway,
    string? RedirectUrl,
    string? ProviderOrderId,
    string? FormFields);

/// <summary>Contains the signed Redsys merchant parameters sent in a payment notification.</summary>
public sealed class RedsysNotificationDto
{
    [Required]
    public string Ds_SignatureVersion { get; set; } = string.Empty;

    [Required]
    public string Ds_MerchantParameters { get; set; } = string.Empty;

    [Required]
    public string Ds_Signature { get; set; } = string.Empty;
}

/// <summary>Identifies the PayPal order approved by the customer.</summary>
public sealed record PayPalCaptureRequestDto
{
    [Required, StringLength(FieldLengths.Payment.ProviderOrderId)]
    public string PayPalOrderId { get; init; } = string.Empty;
}

/// <summary>Reports the result returned by PayPal after a capture request.</summary>
public sealed record PayPalCaptureResponseDto(
    string PayPalOrderId,
    string Status,
    string? CaptureId);

/// <summary>Contains the PayPal webhook event to verify against PayPal's API.</summary>
public sealed class PayPalWebhookPayloadDto
{
    [Required]
    public JsonElement Event { get; set; }
}

public sealed record PayPalWebhookHeadersDto(
    string AuthAlgorithm,
    string CertificateUrl,
    string TransmissionId,
    string TransmissionSignature,
    string TransmissionTime);

public sealed record PaymentLogDto(
    int Id,
    int? OrderHeaderId,
    string? OrderNumber,
    string PaymentGateway,
    int? PaymentAttemptNumber,
    string? PaymentOperationId,
    string? ProviderOrderId,
    string EventType,
    string? GatewayResponseCode,
    bool IsSuccess,
    string RawPayload,
    DateTimeOffset CreatedAtUtc);

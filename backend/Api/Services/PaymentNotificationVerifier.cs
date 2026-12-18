using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.Constants;
using Api.DTOs;

namespace Api.Services;

public enum PaymentVerificationFailure
{
    InvalidNotification,
    InvalidSignature,
    ConfigurationUnavailable
}

public sealed class PaymentVerificationException(
    PaymentVerificationFailure failure,
    string message) : Exception(message)
{
    public PaymentVerificationFailure Failure { get; } = failure;
}

public interface IPaymentNotificationVerifier
{
    Task<VerifiedPaymentNotification> VerifyRedsysAsync(
        RedsysNotificationDto notification,
        CancellationToken cancellationToken);

    Task<VerifiedPaymentNotification> VerifyPayPalAsync(
        PayPalWebhookPayloadDto notification,
        PayPalWebhookHeadersDto headers,
        CancellationToken cancellationToken);
}

public sealed class PaymentNotificationVerifier(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : IPaymentNotificationVerifier
{
    public Task<VerifiedPaymentNotification> VerifyRedsysAsync(
        RedsysNotificationDto notification,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (notification.Ds_SignatureVersion != "HMAC_SHA256_V1" ||
            !TryDecodeBase64Url(notification.Ds_MerchantParameters, out var merchantParameterBytes))
        {
            throw InvalidNotification();
        }

        using var document = JsonDocument.Parse(merchantParameterBytes);
        var root = document.RootElement;
        var orderNumber = GetRequiredString(root, "Ds_Order");
        var amountText = GetRequiredString(root, "Ds_Amount");
        var currencyCode = GetRequiredString(root, "Ds_Currency");
        var responseCode = GetRequiredString(root, "Ds_Response");
        var transactionId = GetOptionalString(root, "Ds_AuthorisationCode");

        var keyText = configuration["REDSYS_SECRET_KEY"] ?? configuration["Redsys:SecretKey"];
        if (string.IsNullOrWhiteSpace(keyText))
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "Redsys notification verification is not configured.");
        }

        byte[] merchantKey;
        try
        {
            merchantKey = Convert.FromBase64String(keyText);
        }
        catch (FormatException)
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "The Redsys secret key configuration is invalid.");
        }

        if (merchantKey.Length != 24)
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "The Redsys secret key must decode to 24 bytes.");
        }

        var diversifiedKey = DeriveRedsysKey(orderNumber, merchantKey);
        using var hmac = new HMACSHA256(diversifiedKey);
        var expectedSignature = hmac.ComputeHash(Encoding.UTF8.GetBytes(notification.Ds_MerchantParameters));
        if (!TryDecodeBase64Url(notification.Ds_Signature, out var receivedSignature) ||
            !CryptographicOperations.FixedTimeEquals(expectedSignature, receivedSignature))
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.InvalidSignature,
                "The Redsys notification signature is invalid.");
        }

        if (!Regex.IsMatch(orderNumber, @"^[A-Z0-9]{12}$", RegexOptions.CultureInvariant) ||
            !long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amountInMinorUnits) ||
            amountInMinorUnits < 0 ||
            !int.TryParse(responseCode, NumberStyles.None, CultureInfo.InvariantCulture, out var numericResponse))
        {
            throw InvalidNotification();
        }

        var configuredRedsysCurrency = configuration["REDSYS_CURRENCY"] ?? configuration["Redsys:Currency"];
        var storeCurrency = configuration["Store:Currency"];
        if (string.IsNullOrWhiteSpace(configuredRedsysCurrency) ||
            !Regex.IsMatch(configuredRedsysCurrency, "^[0-9]{3}$", RegexOptions.CultureInvariant) ||
            string.IsNullOrWhiteSpace(storeCurrency) ||
            !Regex.IsMatch(storeCurrency, "^[A-Z]{3}$", RegexOptions.CultureInvariant))
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "The Redsys currency configuration is invalid.");
        }

        var currency = currencyCode == configuredRedsysCurrency ? storeCurrency : currencyCode;
        var eventId = string.Join(
            ":",
            orderNumber,
            transactionId ?? string.Empty,
            responseCode,
            amountText,
            currencyCode);

        return Task.FromResult(new VerifiedPaymentNotification(
            "REDSYS",
            eventId,
            "Webhook",
            orderNumber,
            amountInMinorUnits / 100m,
            currency,
            numericResponse is >= 0 and < 100,
            responseCode,
            transactionId,
            null,
            JsonSerializer.Serialize(notification)));
    }

    public async Task<VerifiedPaymentNotification> VerifyPayPalAsync(
        PayPalWebhookPayloadDto notification,
        PayPalWebhookHeadersDto headers,
        CancellationToken cancellationToken)
    {
        if (notification.Event.ValueKind != JsonValueKind.Object)
            throw InvalidNotification();

        var (apiBaseUrl, clientId, clientSecret, webhookId) = GetPayPalConfiguration();
        var accessToken = await GetPayPalAccessTokenAsync(
            apiBaseUrl,
            clientId,
            clientSecret,
            cancellationToken);

        using var client = httpClientFactory.CreateClient();
        using var verifyRequest = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(new Uri(apiBaseUrl), "/v1/notifications/verify-webhook-signature"));
        verifyRequest.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        verifyRequest.Content = System.Net.Http.Json.JsonContent.Create(new
        {
            auth_algo = headers.AuthAlgorithm,
            cert_url = headers.CertificateUrl,
            transmission_id = headers.TransmissionId,
            transmission_sig = headers.TransmissionSignature,
            transmission_time = headers.TransmissionTime,
            webhook_id = webhookId,
            webhook_event = notification.Event
        });

        using var verifyResponse = await client.SendAsync(verifyRequest, cancellationToken);
        var verificationJson = await verifyResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!verifyResponse.IsSuccessStatusCode)
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "PayPal webhook verification could not be completed.");
        }

        using var verificationDocument = JsonDocument.Parse(verificationJson);
        if (GetOptionalString(verificationDocument.RootElement, "verification_status") != "SUCCESS")
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.InvalidSignature,
                "The PayPal webhook signature is invalid.");
        }

        var root = notification.Event;
        var eventId = GetRequiredString(root, "id");
        var eventType = GetRequiredString(root, "event_type");
        if (!root.TryGetProperty("resource", out var resource) ||
            resource.ValueKind != JsonValueKind.Object)
        {
            throw InvalidNotification();
        }

        var orderNumber = FindPayPalOrderNumber(resource);
        var (amount, currency) = FindPayPalAmount(resource);
        var transactionId = GetOptionalString(resource, "id");
        var providerOrderId = FindPayPalProviderOrderId(resource, eventType);
        var responseCode = GetOptionalString(resource, "status");
        var isSuccess = eventType == "PAYMENT.CAPTURE.COMPLETED" &&
                        string.Equals(responseCode, "COMPLETED", StringComparison.OrdinalIgnoreCase);

        if (!Regex.IsMatch(orderNumber, @"^\d{12}$", RegexOptions.CultureInvariant))
            throw InvalidNotification();

        return new VerifiedPaymentNotification(
            "PAYPAL",
            eventId,
            eventType,
            orderNumber,
            amount,
            currency,
            isSuccess,
            responseCode,
            transactionId,
            providerOrderId,
            notification.Event.GetRawText());
    }

    private async Task<string> GetPayPalAccessTokenAsync(
        string apiBaseUrl,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient();
        using var tokenRequest = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(new Uri(apiBaseUrl), "/v1/oauth2/token"));
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        tokenRequest.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
        tokenRequest.Content = new StringContent(
            "grant_type=client_credentials",
            Encoding.UTF8,
            "application/x-www-form-urlencoded");

        using var tokenResponse = await client.SendAsync(tokenRequest, cancellationToken);
        if (!tokenResponse.IsSuccessStatusCode)
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "PayPal authentication could not be completed.");
        }

        using var tokenDocument = JsonDocument.Parse(
            await tokenResponse.Content.ReadAsStringAsync(cancellationToken));
        return GetRequiredString(tokenDocument.RootElement, "access_token");
    }

    private (string ApiBaseUrl, string ClientId, string ClientSecret, string WebhookId)
        GetPayPalConfiguration()
    {
        var environment = configuration["PAYPAL_ENVIRONMENT"] ?? configuration["PayPal:Environment"];
        var apiBaseUrl = environment?.ToLowerInvariant() switch
        {
            "sandbox" => "https://api-m.sandbox.paypal.com",
            "live" => "https://api-m.paypal.com",
            _ => throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "PayPal environment must be configured as 'sandbox' or 'live'.")
        };

        var clientId = configuration["PAYPAL_CLIENT_ID"] ?? configuration["PayPal:ClientId"];
        var clientSecret = configuration["PAYPAL_CLIENT_SECRET"] ?? configuration["PayPal:ClientSecret"];
        var webhookId = configuration["PAYPAL_WEBHOOK_ID"] ?? configuration["PayPal:WebhookId"];
        if (string.IsNullOrWhiteSpace(clientId) ||
            string.IsNullOrWhiteSpace(clientSecret) ||
            string.IsNullOrWhiteSpace(webhookId))
        {
            throw new PaymentVerificationException(
                PaymentVerificationFailure.ConfigurationUnavailable,
                "PayPal webhook verification is not fully configured.");
        }

        return (apiBaseUrl, clientId, clientSecret, webhookId);
    }

    private static byte[] DeriveRedsysKey(string orderNumber, byte[] merchantKey)
    {
        var orderBytes = Encoding.UTF8.GetBytes(orderNumber);
        var paddedLength = ((orderBytes.Length + 7) / 8) * 8;
        var paddedOrder = new byte[paddedLength];
        Buffer.BlockCopy(orderBytes, 0, paddedOrder, 0, orderBytes.Length);

        using var tripleDes = TripleDES.Create();
        tripleDes.Key = merchantKey;
        tripleDes.Mode = CipherMode.CBC;
        tripleDes.Padding = PaddingMode.None;
        tripleDes.IV = new byte[8];

        using var encryptor = tripleDes.CreateEncryptor();
        return encryptor.TransformFinalBlock(paddedOrder, 0, paddedOrder.Length);
    }

    private static string FindPayPalOrderNumber(JsonElement resource)
    {
        var customId = GetOptionalString(resource, "custom_id");
        if (!string.IsNullOrWhiteSpace(customId))
            return customId;

        var invoiceId = GetOptionalString(resource, "invoice_id");
        if (invoiceId is not null)
        {
            if (Regex.IsMatch(invoiceId, @"^\d{12}$", RegexOptions.CultureInvariant))
                return invoiceId;
            if (Regex.IsMatch(invoiceId, @"^\d{12}-\d+$", RegexOptions.CultureInvariant))
                return invoiceId[..FieldLengths.Order.Number];
        }

        if (resource.TryGetProperty("purchase_units", out var purchaseUnits) &&
            purchaseUnits.ValueKind == JsonValueKind.Array &&
            purchaseUnits.GetArrayLength() > 0)
        {
            return GetOptionalString(purchaseUnits[0], "reference_id")
                ?? throw InvalidNotification();
        }

        throw InvalidNotification();
    }

    private static string? FindPayPalProviderOrderId(JsonElement resource, string eventType)
    {
        if (resource.TryGetProperty("supplementary_data", out var supplementaryData) &&
            supplementaryData.ValueKind == JsonValueKind.Object &&
            supplementaryData.TryGetProperty("related_ids", out var relatedIds) &&
            relatedIds.ValueKind == JsonValueKind.Object)
        {
            var relatedOrderId = GetOptionalString(relatedIds, "order_id");
            if (relatedOrderId is not null)
                return relatedOrderId;
        }

        return eventType.StartsWith("CHECKOUT.ORDER.", StringComparison.Ordinal)
            ? GetOptionalString(resource, "id")
            : null;
    }

    private static (decimal Amount, string Currency) FindPayPalAmount(JsonElement resource)
    {
        JsonElement amountElement;
        if (!resource.TryGetProperty("amount", out amountElement) &&
            resource.TryGetProperty("purchase_units", out var purchaseUnits) &&
            purchaseUnits.ValueKind == JsonValueKind.Array &&
            purchaseUnits.GetArrayLength() > 0)
        {
            amountElement = purchaseUnits[0].GetProperty("amount");
        }

        if (amountElement.ValueKind != JsonValueKind.Object ||
            !decimal.TryParse(
                GetRequiredString(amountElement, "value"),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var amount))
        {
            throw InvalidNotification();
        }

        return (amount, GetRequiredString(amountElement, "currency_code"));
    }

    private static string GetRequiredString(JsonElement element, string propertyName) =>
        GetOptionalString(element, propertyName)
        ?? throw InvalidNotification();

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value) ||
            value.ValueKind != JsonValueKind.String)
            return null;

        var result = value.GetString();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static bool TryDecodeBase64Url(string value, out byte[] bytes)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        try
        {
            bytes = Convert.FromBase64String(base64);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }

    private static PaymentVerificationException InvalidNotification() =>
        new(PaymentVerificationFailure.InvalidNotification, "The payment notification is invalid.");
}

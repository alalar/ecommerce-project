using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.Constants;
using Api.DTOs;

namespace Api.Services;

public enum PaymentProcessingFailure
{
    InvalidRequest,
    OrderNotFound,
    CustomerMismatch,
    OrderConflict,
    ProviderUnavailable
}

public sealed class PaymentProcessingException(
    PaymentProcessingFailure failure,
    string message) : Exception(message)
{
    public PaymentProcessingFailure Failure { get; } = failure;
}

public interface IPaymentProcessingService
{
    Task<InitiatePaymentResponseDto> InitiateAsync(
        InitiatePaymentRequestDto request,
        string? idempotencyKey,
        string? checkoutIdempotencyKey,
        int? customerId,
        CancellationToken cancellationToken);

    Task<PayPalCaptureResponseDto> CapturePayPalAsync(
        string orderNumber,
        PayPalCaptureRequestDto request,
        string? idempotencyKey,
        string? checkoutIdempotencyKey,
        int? customerId,
        CancellationToken cancellationToken);
}

public sealed class PaymentProcessingService(
    IOrderService orderService,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : IPaymentProcessingService
{
    public async Task<InitiatePaymentResponseDto> InitiateAsync(
        InitiatePaymentRequestDto request,
        string? idempotencyKey,
        string? checkoutIdempotencyKey,
        int? customerId,
        CancellationToken cancellationToken)
    {
        try
        {
            ValidateIdempotencyKey(idempotencyKey);
            ValidateIdempotencyKey(checkoutIdempotencyKey, "Checkout-Idempotency-Key");
            var attemptNumber = ParsePaymentAttemptNumber(request.OrderNumber, idempotencyKey!);
            var context = await GetPaymentContextAsync(
                request.OrderNumber,
                checkoutIdempotencyKey,
                customerId,
                cancellationToken);

            if (!string.Equals(context.Order.PaymentMethodCode, request.PaymentGateway, StringComparison.Ordinal))
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.OrderConflict,
                    "The requested payment gateway does not match the order's payment method.");
            }

            var existingAttempt = await orderService.GetPaymentAttemptAsync(
                request.OrderNumber,
                checkoutIdempotencyKey,
                request.PaymentGateway,
                idempotencyKey!,
                cancellationToken);
            if (existingAttempt is not null)
                return DeserializePaymentResponse(existingAttempt.ResponsePayload);

            var state = await orderService.GetPaymentAttemptStateAsync(
                request.OrderNumber,
                checkoutIdempotencyKey,
                request.PaymentGateway,
                cancellationToken);
            if (!CanStartPaymentAttempt(state, attemptNumber))
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.OrderConflict,
                    "A new payment attempt is allowed only after the previous attempt has definitively failed.");
            }

            var paymentOperationId = request.PaymentGateway == "REDSYS"
                ? attemptNumber == 1
                    ? request.OrderNumber
                    : CreateRedsysOperationId()
                : null;
            var response = request.PaymentGateway switch
            {
                "REDSYS" => CreateRedsysForm(context.Order, paymentOperationId!),
                "PAYPAL" => await CreatePayPalOrderAsync(
                    context,
                    idempotencyKey!,
                    checkoutIdempotencyKey,
                    cancellationToken),
                _ => throw new PaymentProcessingException(
                    PaymentProcessingFailure.InvalidRequest,
                    "The payment gateway is not supported.")
            };

            var saved = await orderService.SavePaymentAttemptAsync(
                request.OrderNumber,
                checkoutIdempotencyKey,
                request.PaymentGateway,
                idempotencyKey!,
                attemptNumber,
                paymentOperationId,
                response.ProviderOrderId,
                JsonSerializer.Serialize(response),
                cancellationToken);
            if (saved)
                return response;

            var concurrentAttempt = await orderService.GetPaymentAttemptAsync(
                request.OrderNumber,
                checkoutIdempotencyKey,
                request.PaymentGateway,
                idempotencyKey!,
                cancellationToken);
            return concurrentAttempt is null
                ? throw new PaymentProcessingException(
                    PaymentProcessingFailure.OrderConflict,
                    "The payment attempt could not be retrieved after a concurrent request.")
                : DeserializePaymentResponse(concurrentAttempt.ResponsePayload);
        }
        catch (OrderServiceException exception)
        {
            throw ToPaymentProcessingException(exception);
        }
        catch (PaymentProcessingException exception)
        {
            if (exception.Failure == PaymentProcessingFailure.ProviderUnavailable)
            {
                await RecordPaymentAttemptAsync(
                    request.OrderNumber,
                    request.PaymentGateway,
                    "InitPayment",
                    false,
                    exception.Failure.ToString(),
                    new
                    {
                        orderNumber = request.OrderNumber,
                        paymentGateway = request.PaymentGateway,
                        outcome = exception.Failure.ToString()
                    },
                    cancellationToken);
            }

            throw;
        }
    }

    public async Task<PayPalCaptureResponseDto> CapturePayPalAsync(
        string orderNumber,
        PayPalCaptureRequestDto request,
        string? idempotencyKey,
        string? checkoutIdempotencyKey,
        int? customerId,
        CancellationToken cancellationToken)
    {
        try
        {
            ValidateIdempotencyKey(idempotencyKey);
            ValidateIdempotencyKey(checkoutIdempotencyKey, "Checkout-Idempotency-Key");
            var attemptNumber = ParsePaymentAttemptNumber(orderNumber, idempotencyKey!);
            var context = await GetPaymentContextAsync(
                orderNumber,
                checkoutIdempotencyKey,
                customerId,
                cancellationToken);

            if (!string.Equals(context.Order.PaymentMethodCode, "PAYPAL", StringComparison.Ordinal))
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.OrderConflict,
                    "The order does not use PayPal.");
            }

            var paymentAttempt = await orderService.GetPaymentAttemptAsync(
                orderNumber,
                checkoutIdempotencyKey,
                "PAYPAL",
                idempotencyKey!,
                cancellationToken);
            if (string.IsNullOrWhiteSpace(paymentAttempt?.ProviderOrderId) ||
                !string.Equals(paymentAttempt.ProviderOrderId, request.PayPalOrderId, StringComparison.Ordinal))
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.OrderConflict,
                    "The PayPal order identifier does not match the selected payment attempt.");
            }

            var paypal = GetPayPalConfiguration(requireReturnUrls: false);
            var accessToken = await GetPayPalAccessTokenAsync(paypal, cancellationToken);
            using var httpClient = httpClientFactory.CreateClient();
            using var captureRequest = new HttpRequestMessage(
                HttpMethod.Post,
                new Uri(new Uri(paypal.ApiBaseUrl), $"/v2/checkout/orders/{Uri.EscapeDataString(paymentAttempt.ProviderOrderId)}/capture"));
            captureRequest.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            captureRequest.Headers.Add("PayPal-Request-Id", $"{idempotencyKey}-capture");
            captureRequest.Content = new StringContent("{}", Encoding.UTF8, "application/json");

            using var response = await SendProviderRequestAsync(httpClient, captureRequest, cancellationToken);
            using var document = await ReadProviderResponseAsync(response, "PayPal capture", cancellationToken);
            var root = document.RootElement;
            var capturedOrderId = GetJsonString(root, "id");
            if (!string.Equals(capturedOrderId, paymentAttempt.ProviderOrderId, StringComparison.Ordinal))
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.ProviderUnavailable,
                    "PayPal returned an order identifier that does not match the requested order.");
            }

            var status = GetJsonString(root, "status");
            var captureId = FindCaptureId(root);
            await RecordPaymentAttemptAsync(
                orderNumber,
                "PAYPAL",
                "Capture",
                true,
                status,
                new
                {
                    orderNumber,
                    providerOrderId = capturedOrderId,
                    status,
                    captureId
                },
                cancellationToken,
                attemptNumber,
                providerOrderId: capturedOrderId);

            if (string.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(captureId) &&
                TryGetCaptureAmount(root, out var capturedAmount, out var capturedCurrency))
            {
                var verified = new VerifiedPaymentNotification(
                    "PAYPAL",
                    $"capture:{captureId}",
                    "PAYMENT.CAPTURE.COMPLETED",
                    orderNumber,
                    capturedAmount,
                    capturedCurrency,
                    IsSuccess: true,
                    status,
                    captureId,
                    capturedOrderId,
                    root.GetRawText());

                await orderService.HandlePaymentNotificationAsync(verified, cancellationToken);
            }

            return new PayPalCaptureResponseDto(capturedOrderId, status, captureId);
        }
        catch (PaymentProcessingException exception)
        {
            if (exception.Failure == PaymentProcessingFailure.ProviderUnavailable)
            {
                await RecordPaymentAttemptAsync(
                    orderNumber,
                    "PAYPAL",
                    "Capture",
                    false,
                    exception.Failure.ToString(),
                    new
                    {
                        orderNumber,
                        providerOrderId = request.PayPalOrderId,
                        outcome = exception.Failure.ToString()
                    },
                    cancellationToken,
                    paymentAttemptNumber: null,
                    providerOrderId: request.PayPalOrderId);
            }

            throw;
        }
    }
    private static bool TryGetCaptureAmount(
        System.Text.Json.JsonElement root,
        out decimal amount,
        out string currency)
    {
        amount = 0m;
        currency = string.Empty;

        if (!root.TryGetProperty("purchase_units", out var units) ||
            units.ValueKind != System.Text.Json.JsonValueKind.Array ||
            units.GetArrayLength() == 0 ||
            !units[0].TryGetProperty("payments", out var payments) ||
            !payments.TryGetProperty("captures", out var captures) ||
            captures.ValueKind != System.Text.Json.JsonValueKind.Array ||
            captures.GetArrayLength() == 0 ||
            !captures[0].TryGetProperty("amount", out var amountEl))
        {
            return false;
        }

        var valueText = amountEl.TryGetProperty("value", out var valueProp)
            ? valueProp.GetString()
            : null;
        var currencyText = amountEl.TryGetProperty("currency_code", out var currencyProp)
            ? currencyProp.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(currencyText) ||
            !decimal.TryParse(
                valueText,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out amount))
        {
            return false;
        }

        currency = currencyText;
        return true;
    }


    private Task RecordPaymentAttemptAsync(
        string? orderNumber,
        string paymentGateway,
        string eventType,
        bool isSuccess,
        string? responseCode,
        object payload,
        CancellationToken cancellationToken,
        int? paymentAttemptNumber = null,
        string? paymentOperationId = null,
        string? providerOrderId = null) =>
        orderService.RecordPaymentAttemptAsync(
            orderNumber,
            paymentGateway,
            eventType,
            isSuccess,
            responseCode,
            JsonSerializer.Serialize(payload),
            cancellationToken,
            paymentAttemptNumber,
            paymentOperationId,
            providerOrderId);

    private async Task<PaymentOrderContext> GetPaymentContextAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        int? customerId,
        CancellationToken cancellationToken)
    {
        try
        {
            var context = await orderService.GetPaymentContextAsync(
                orderNumber,
                checkoutIdempotencyKey,
                cancellationToken);
            if (context is null)
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.OrderNotFound,
                    "The order was not found or the guest checkout authorization is invalid.");
            }

            if (context.Order.CustomerId != customerId)
            {
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.CustomerMismatch,
                    "The authenticated customer does not own this order.");
            }

            return context;
        }
        catch (OrderServiceException exception)
        {
            throw ToPaymentProcessingException(exception);
        }
    }

    private static PaymentProcessingException ToPaymentProcessingException(
        OrderServiceException exception)
    {
        var failure = exception.Failure switch
        {
            OrderFailure.InvalidIdempotencyKey => PaymentProcessingFailure.InvalidRequest,
            OrderFailure.OrderNotPending or OrderFailure.ReservationExpired or
                OrderFailure.IdempotencyConflict => PaymentProcessingFailure.OrderConflict,
            _ => PaymentProcessingFailure.OrderNotFound
        };
        return new PaymentProcessingException(failure, exception.Message);
    }

    private InitiatePaymentResponseDto CreateRedsysForm(
        OrderDetailsDto order,
        string paymentOperationId)
    {
        var paymentUrl = RequireHttpsUrl(
            "REDSYS_PAYMENT_URL", "Redsys:PaymentUrl");
        var merchantUrl = RequireHttpsUrl(
            "REDSYS_MERCHANT_URL", "Redsys:MerchantUrl");
        var okUrl = RequireHttpsUrl("REDSYS_URL_OK", "Redsys:UrlOk");
        var koUrl = RequireHttpsUrl("REDSYS_URL_KO", "Redsys:UrlKo");
        var merchantCode = RequireSetting("REDSYS_MERCHANT_CODE", "Redsys:MerchantCode");
        var terminal = RequireSetting("REDSYS_TERMINAL", "Redsys:Terminal");
        var secret = RequireSetting("REDSYS_SECRET_KEY", "Redsys:SecretKey");
        var currency = RequireSetting("REDSYS_CURRENCY", "Redsys:Currency");
        var transactionType = RequireSetting("REDSYS_TRANSACTION_TYPE", "Redsys:TransactionType");
        var merchantName = RequireSetting("REDSYS_MERCHANT_NAME", "Redsys:MerchantName");

        if (!Regex.IsMatch(merchantCode, "^[0-9]{9}$", RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(terminal, "^[0-9]{1,3}$", RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(currency, "^[0-9]{3}$", RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(transactionType, "^[0-9]$", RegexOptions.CultureInvariant) ||
            string.IsNullOrWhiteSpace(merchantName) ||
            merchantName.Length > 25)
        {
            throw ProviderConfigurationUnavailable("The Redsys configuration is invalid.");
        }

        byte[] merchantKey;
        try
        {
            merchantKey = Convert.FromBase64String(secret);
        }
        catch (FormatException)
        {
            throw ProviderConfigurationUnavailable("The Redsys secret key configuration is invalid.");
        }

        if (merchantKey.Length != 24)
            throw ProviderConfigurationUnavailable("The Redsys secret key must decode to 24 bytes.");

        var amount = decimal.Round(order.Total * 100m, 0, MidpointRounding.AwayFromZero);
        if (amount < 0 || amount > long.MaxValue || decimal.Truncate(amount) != amount)
            throw ProviderConfigurationUnavailable("The order amount cannot be represented for Redsys.");

        var merchantParameters = new Dictionary<string, string>
        {
            ["DS_MERCHANT_AMOUNT"] = amount.ToString("0", CultureInfo.InvariantCulture),
            ["DS_MERCHANT_ORDER"] = paymentOperationId,
            ["DS_MERCHANT_MERCHANTCODE"] = merchantCode,
            ["DS_MERCHANT_CURRENCY"] = currency,
            ["DS_MERCHANT_TRANSACTIONTYPE"] = transactionType,
            ["DS_MERCHANT_TERMINAL"] = terminal,
            ["DS_MERCHANT_MERCHANTURL"] = merchantUrl,
            ["DS_MERCHANT_URLOK"] = okUrl,
            ["DS_MERCHANT_URLKO"] = koUrl,
            ["DS_MERCHANT_MERCHANTNAME"] = merchantName
        };

        string encodedParameters;
        string signature;
        try
        {
            encodedParameters = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(merchantParameters)));
            var diversifiedKey = DeriveRedsysKey(paymentOperationId, merchantKey);
            using var hmac = new HMACSHA256(diversifiedKey);
            signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(encodedParameters)));
        }
        catch (CryptographicException)
        {
            throw ProviderConfigurationUnavailable("The Redsys secret key configuration is invalid.");
        }

        var formFields = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["Ds_SignatureVersion"] = "HMAC_SHA256_V1",
            ["Ds_MerchantParameters"] = encodedParameters,
            ["Ds_Signature"] = signature
        });

        return new InitiatePaymentResponseDto("REDSYS", paymentUrl, null, formFields);
    }

    private async Task<InitiatePaymentResponseDto> CreatePayPalOrderAsync(
        PaymentOrderContext context,
        string paymentAttemptKey,
        string? checkoutIdempotencyKey,
        CancellationToken cancellationToken)
    {
        var paypal = GetPayPalConfiguration(requireReturnUrls: true);
        var accessToken = await GetPayPalAccessTokenAsync(paypal, cancellationToken);
        using var httpClient = httpClientFactory.CreateClient();
        using var createRequest = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(new Uri(paypal.ApiBaseUrl), "/v2/checkout/orders"));
        createRequest.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        createRequest.Headers.Add("PayPal-Request-Id", paymentAttemptKey);
        createRequest.Content = System.Net.Http.Json.JsonContent.Create(new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    reference_id = context.Order.OrderNumber,
                    custom_id = context.Order.OrderNumber,
                    invoice_id = paymentAttemptKey,
                    amount = new
                    {
                        currency_code = context.Order.Currency,
                        value = context.Order.Total.ToString("0.00", CultureInfo.InvariantCulture)
                    }
                }
            },
            application_context = new
            {
                return_url = paypal.ReturnUrl,
                cancel_url = paypal.CancelUrl
            }
        });

        using var response = await SendProviderRequestAsync(httpClient, createRequest, cancellationToken);
        using var document = await ReadProviderResponseAsync(response, "PayPal order creation", cancellationToken);
        var root = document.RootElement;
        var providerOrderId = GetJsonString(root, "id");
        if (providerOrderId.Length > FieldLengths.Payment.ProviderOrderId)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                "PayPal returned an invalid order identifier.");
        }

        var approvalUrl = FindApprovalUrl(root);
        if (!Uri.TryCreate(approvalUrl, UriKind.Absolute, out var approvalUri) ||
            approvalUri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(approvalUri.Host))
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                "PayPal did not return a valid approval URL.");
        }

        try
        {
            await orderService.SavePayPalOrderIdAsync(
                context.Order.OrderNumber,
                checkoutIdempotencyKey ?? string.Empty,
                providerOrderId,
                cancellationToken);
        }
        catch (OrderServiceException exception)
        {
            var failure = exception.Failure switch
            {
                OrderFailure.OrderNotFound => PaymentProcessingFailure.OrderNotFound,
                OrderFailure.OrderNotPending or OrderFailure.ReservationExpired or
                    OrderFailure.IdempotencyConflict => PaymentProcessingFailure.OrderConflict,
                _ => PaymentProcessingFailure.InvalidRequest
            };
            throw new PaymentProcessingException(failure, exception.Message);
        }

        return new InitiatePaymentResponseDto("PAYPAL", approvalUrl, providerOrderId, null);
    }

    private async Task<string> GetPayPalAccessTokenAsync(
        PayPalConfiguration paypal,
        CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient();
        using var tokenRequest = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(new Uri(paypal.ApiBaseUrl), "/v1/oauth2/token"));
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{paypal.ClientId}:{paypal.ClientSecret}"));
        tokenRequest.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
        tokenRequest.Content = new StringContent(
            "grant_type=client_credentials",
            Encoding.UTF8,
            "application/x-www-form-urlencoded");

        using var response = await SendProviderRequestAsync(client, tokenRequest, cancellationToken);
        using var document = await ReadProviderResponseAsync(response, "PayPal authentication", cancellationToken);
        return GetJsonString(document.RootElement, "access_token");
    }

    private PayPalConfiguration GetPayPalConfiguration(bool requireReturnUrls)
    {
        var environment = configuration["PAYPAL_ENVIRONMENT"] ?? configuration["PayPal:Environment"];
        var apiBaseUrl = environment?.ToLowerInvariant() switch
        {
            "sandbox" => "https://api-m.sandbox.paypal.com",
            "live" => "https://api-m.paypal.com",
            _ => throw ProviderConfigurationUnavailable(
                "PayPal environment must be configured as 'sandbox' or 'live'.")
        };
        var clientId = RequireSetting("PAYPAL_CLIENT_ID", "PayPal:ClientId");
        var clientSecret = RequireSetting("PAYPAL_CLIENT_SECRET", "PayPal:ClientSecret");
        var returnUrl = requireReturnUrls
            ? RequireHttpsUrl("PAYPAL_RETURN_URL", "PayPal:ReturnUrl")
            : null;
        var cancelUrl = requireReturnUrls
            ? RequireHttpsUrl("PAYPAL_CANCEL_URL", "PayPal:CancelUrl")
            : null;

        return new PayPalConfiguration(apiBaseUrl, clientId, clientSecret, returnUrl, cancelUrl);
    }

    private static async Task<HttpResponseMessage> SendProviderRequestAsync(
        HttpClient client,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                response.Dispose();
                throw new PaymentProcessingException(
                    PaymentProcessingFailure.ProviderUnavailable,
                    "The payment provider could not complete the request.");
            }

            return response;
        }
        catch (HttpRequestException)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                "The payment provider could not be reached.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                "The payment provider request timed out.");
        }
    }

    private static async Task<JsonDocument> ReadProviderResponseAsync(
        HttpResponseMessage response,
        string operation,
        CancellationToken cancellationToken)
    {
        try
        {
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonDocument.Parse(content);
        }
        catch (JsonException)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                $"{operation} returned an invalid response.");
        }
        catch (HttpRequestException)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                $"{operation} could not be read from the payment provider.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.ProviderUnavailable,
                $"{operation} timed out.");
        }
    }

    private string RequireSetting(params string[] keys)
    {
        var value = keys.Select(key => configuration[key]).FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate));
        if (value is null)
            throw ProviderConfigurationUnavailable($"Required payment configuration '{keys[0]}' is missing.");

        return value.Trim();
    }

    private string RequireHttpsUrl(params string[] keys)
    {
        var value = RequireSetting(keys);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            throw ProviderConfigurationUnavailable($"Payment configuration '{keys[0]}' must be an absolute HTTPS URL.");
        }

        return uri.AbsoluteUri;
    }

    private static void ValidateIdempotencyKey(
        string? idempotencyKey,
        string headerName = "Idempotency-Key")
    {
        var key = idempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(key) ||
            key.Length > FieldLengths.Customer.IdempotencyKey ||
            !Regex.IsMatch(key, "^[A-Za-z0-9._:-]+$", RegexOptions.CultureInvariant))
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.InvalidRequest,
                $"A valid {headerName} header is required.");
        }
    }

    private static int ParsePaymentAttemptNumber(string orderNumber, string idempotencyKey)
    {
        if (!Regex.IsMatch(orderNumber, @"^\d{12}$", RegexOptions.CultureInvariant))
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.InvalidRequest,
                "The order number must contain exactly 12 digits.");
        }

        if (string.Equals(idempotencyKey, orderNumber, StringComparison.Ordinal))
            return 1;

        var prefix = $"{orderNumber}-";
        if (!idempotencyKey.StartsWith(prefix, StringComparison.Ordinal) ||
            !int.TryParse(
                idempotencyKey.AsSpan(prefix.Length),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var attemptNumber) ||
            attemptNumber < 2)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.InvalidRequest,
                "The payment idempotency key must be the order number or an order-number retry key.");
        }

        return attemptNumber;
    }

    private static bool CanStartPaymentAttempt(PaymentAttemptState state, int attemptNumber) =>
        state.LatestAttemptNumber == 0
            ? attemptNumber == 1
            : state.LatestAttemptFailed && attemptNumber == state.LatestAttemptNumber + 1;

    private static InitiatePaymentResponseDto DeserializePaymentResponse(string payload)
    {
        try
        {
            return JsonSerializer.Deserialize<InitiatePaymentResponseDto>(payload)
                ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new PaymentProcessingException(
                PaymentProcessingFailure.OrderConflict,
                "The stored response for this payment attempt is invalid.");
        }
    }

    private static string CreateRedsysOperationId()
    {
        const string characters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        var operationId = new char[FieldLengths.Payment.OperationId];
        for (var index = 0; index < operationId.Length; index++)
            operationId[index] = characters[RandomNumberGenerator.GetInt32(characters.Length)];

        return new string(operationId);
    }

    private static string FindApprovalUrl(JsonElement root)
    {
        if (!root.TryGetProperty("links", out var links) || links.ValueKind != JsonValueKind.Array)
            return string.Empty;

        foreach (var link in links.EnumerateArray())
        {
            if (GetJsonString(link, "rel") == "approve")
                return GetJsonString(link, "href");
        }

        return string.Empty;
    }

    private static string? FindCaptureId(JsonElement root)
    {
        if (!root.TryGetProperty("purchase_units", out var units) ||
            units.ValueKind != JsonValueKind.Array ||
            units.GetArrayLength() == 0 ||
            !units[0].TryGetProperty("payments", out var payments) ||
            !payments.TryGetProperty("captures", out var captures) ||
            captures.ValueKind != JsonValueKind.Array ||
            captures.GetArrayLength() == 0)
        {
            return null;
        }

        return GetJsonString(captures[0], "id");
    }

    private static string GetJsonString(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(property.GetString()))
        {
            return property.GetString()!;
        }

        throw new PaymentProcessingException(
            PaymentProcessingFailure.ProviderUnavailable,
            $"The payment provider response is missing '{propertyName}'.");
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

    private static string Base64UrlEncode(byte[] value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static PaymentProcessingException ProviderConfigurationUnavailable(string message) =>
        new(PaymentProcessingFailure.ProviderUnavailable, message);

    private sealed record PayPalConfiguration(
        string ApiBaseUrl,
        string ClientId,
        string ClientSecret,
        string? ReturnUrl,
        string? CancelUrl);
}

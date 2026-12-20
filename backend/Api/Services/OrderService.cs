using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.Constants;
using Api.Data;
using Api.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;


namespace Api.Services;

public enum OrderFailure
{
    InvalidIdempotencyKey,
    IdempotencyConflict,
    PaymentMethodUnavailable,
    CustomerUnavailable,
    ProductUnavailable,
    InvalidCatalogData,
    OrderNotFound,
    OrderNotPending,
    ReservationExpired
}

public sealed record VerifiedPaymentNotification(
    string PaymentGateway,
    string GatewayEventId,
    string EventType,
    string OrderNumber,
    decimal Amount,
    string Currency,
    bool IsSuccess,
    string? GatewayResponseCode,
    string? PaymentTransactionId,
    string? ProviderOrderId,
    string RawPayload);

public enum PaymentNotificationResult
{
    Processed,
    Duplicate,
    UnknownOrder,
    PaymentMismatch,
    LatePayment
}

public sealed class OrderServiceException(OrderFailure failure, string message) : Exception(message)
{
    public OrderFailure Failure { get; } = failure;
}

public sealed record PaymentOrderContext(
    OrderDetailsDto Order,
    DateTimeOffset? ReservationExpiresAtUtc,
    string? ProviderOrderId);

public sealed record PaymentAttemptDetails(
    int AttemptNumber,
    string? PaymentOperationId,
    string? ProviderOrderId,
    string ResponsePayload);

public sealed record PaymentAttemptState(int LatestAttemptNumber, bool LatestAttemptFailed);

public interface IOrderService
{
    Task<OrderDetailsDto> CreateAsync(
        CreateOrderRequestDto request,
        string? idempotencyKey,
        int? customerId,
        CancellationToken cancellationToken);

    Task<OrderDetailsDto?> GetByNumberAsync(
        string orderNumber,
        string? idempotencyKey,
        CancellationToken cancellationToken);

    Task<PaymentOrderContext?> GetPaymentContextAsync(
        string orderNumber,
        string? idempotencyKey,
        CancellationToken cancellationToken);

    Task<PaymentAttemptDetails?> GetPaymentAttemptAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        string paymentGateway,
        string paymentAttemptKey,
        CancellationToken cancellationToken);

    Task<PaymentAttemptState> GetPaymentAttemptStateAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        string paymentGateway,
        CancellationToken cancellationToken);

    Task<bool> SavePaymentAttemptAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        string paymentGateway,
        string paymentAttemptKey,
        int attemptNumber,
        string? paymentOperationId,
        string? providerOrderId,
        string responsePayload,
        CancellationToken cancellationToken);

    Task SavePayPalOrderIdAsync(
        string orderNumber,
        string idempotencyKey,
        string providerOrderId,
        CancellationToken cancellationToken);

    Task RecordPaymentAttemptAsync(
        string? orderNumber,
        string paymentGateway,
        string eventType,
        bool isSuccess,
        string? responseCode,
        string rawPayload,
        CancellationToken cancellationToken,
        int? paymentAttemptNumber = null,
        string? paymentOperationId = null,
        string? providerOrderId = null);

    Task CancelPendingAsync(
        string orderNumber,
        string? idempotencyKey,
        CancellationToken cancellationToken);

    Task<OrderDetailsDto?> CancelPendingForAdminAsync(
        string orderNumber,
        CancellationToken cancellationToken);

    Task ExpirePendingReservationsAsync(CancellationToken cancellationToken);

    Task<PaymentNotificationResult> HandlePaymentNotificationAsync(
        VerifiedPaymentNotification notification,
        CancellationToken cancellationToken);
}

public sealed class OrderService(
    AppDbContext context,
    IShippingQuoteService shippingQuoteService,
    IOptions<CheckoutOptions> checkoutOptions,
    IOptions<LocalizationOptions> localizationOptions,
    IOptions<StoreOptions> storeOptions,
    IOrderEmailService? orderEmailService = null) : IOrderService
{
    private const long MaximumAnnualSequence = 9_999_999_999;
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;
    private readonly string currency = storeOptions.Value.Currency;

    public async Task<OrderDetailsDto> CreateAsync(
        CreateOrderRequestDto request,
        string? idempotencyKey,
        int? customerId,
        CancellationToken cancellationToken)
    {
        var key = NormalizeIdempotencyKey(idempotencyKey);
        var languageCode = string.IsNullOrWhiteSpace(request.LanguageCode)
            ? defaultLanguage
            : request.LanguageCode.Trim().ToLowerInvariant();
        var requestHash = ComputeRequestHash(request, customerId, languageCode);
        var currentYear = DateTime.UtcNow.Year;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                return await CreateOnceAsync(
                    request,
                    key,
                    requestHash,
                    customerId,
                    languageCode,
                    cancellationToken);
            }
            catch (DbUpdateException)
            {
                context.ChangeTracker.Clear();

                var existing = await context.OrderHeaders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(order => order.IdempotencyKey == key, cancellationToken);
                if (existing is not null)
                {
                    if (existing.RequestHash != requestHash)
                        throw IdempotencyConflict();

                    var existingResponse = await LoadOrderResponseAsync(
                        existing.OrderNumber,
                        cancellationToken);
                    if (existingResponse is not null)
                        return existingResponse;
                }

                var counterExists = await context.OrderNumberCounters
                    .AnyAsync(counter => counter.Year == currentYear, cancellationToken);
                if (!counterExists || attempt == 2)
                    throw;
            }
        }

        throw new InvalidOperationException("The order could not be created after retrying a concurrent update.");
    }

    public async Task<OrderDetailsDto?> GetByNumberAsync(
        string orderNumber,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return null;

        var key = NormalizeIdempotencyKey(idempotencyKey);
        var order = await context.OrderHeaders
            .AsNoTracking()
            .Include(item => item.PaymentMethod)
            .Include(item => item.Details)
            .FirstOrDefaultAsync(
                item => item.OrderNumber == orderNumber && item.IdempotencyKey == key,
                cancellationToken);

        return order?.PaymentMethod is null
            ? null
            : ToDetailsDto(order, order.Details, order.PaymentMethod);
    }

    public async Task<PaymentOrderContext?> GetPaymentContextAsync(
        string orderNumber,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var order = await context.OrderHeaders
            .AsNoTracking()
            .Include(item => item.PaymentMethod)
            .Include(item => item.Details)
            .FirstOrDefaultAsync(
                item => item.OrderNumber == orderNumber,
                cancellationToken);

        if (order?.PaymentMethod is null)
            return null;
        if (!string.Equals(
                order.IdempotencyKey,
                NormalizeOptionalIdempotencyKey(idempotencyKey),
                StringComparison.Ordinal))
        {
            return null;
        }

        var now = DateTime.UtcNow;
        if (order.OrderStatus != "PendingPayment")
            throw new OrderServiceException(OrderFailure.OrderNotPending, "The order is not awaiting payment.");
        if (order.ReservationExpiresAtUtc is not DateTime expiresAt || expiresAt <= now)
            throw new OrderServiceException(OrderFailure.ReservationExpired, "The payment reservation has expired.");

        return new PaymentOrderContext(
            ToDetailsDto(order, order.Details, order.PaymentMethod),
            new DateTimeOffset(DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc)),
            order.ExternalId);
    }

    public async Task<PaymentAttemptDetails?> GetPaymentAttemptAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        string paymentGateway,
        string paymentAttemptKey,
        CancellationToken cancellationToken)
    {
        var orderId = await GetPaymentOrderIdAsync(
            orderNumber,
            checkoutIdempotencyKey,
            cancellationToken);
        if (orderId is null)
            return null;

        return await context.PaymentLogs
            .AsNoTracking()
            .Where(log =>
                log.OrderHeaderId == orderId &&
                log.PaymentGateway == paymentGateway &&
                log.EventType == "InitPayment" &&
                log.PaymentAttemptKey == paymentAttemptKey)
            .Select(log => new PaymentAttemptDetails(
                log.PaymentAttemptNumber ?? 0,
                log.PaymentOperationId,
                log.ProviderOrderId,
                log.RawPayload))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PaymentAttemptState> GetPaymentAttemptStateAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        string paymentGateway,
        CancellationToken cancellationToken)
    {
        var orderId = await GetPaymentOrderIdAsync(
            orderNumber,
            checkoutIdempotencyKey,
            cancellationToken);
        if (orderId is null)
            throw new OrderServiceException(OrderFailure.OrderNotFound, "The order was not found.");

        var latestAttempt = await context.PaymentLogs
            .AsNoTracking()
            .Where(log =>
                log.OrderHeaderId == orderId &&
                log.PaymentGateway == paymentGateway &&
                log.EventType == "InitPayment" &&
                log.PaymentAttemptNumber != null)
            .OrderByDescending(log => log.PaymentAttemptNumber)
            .Select(log => log.PaymentAttemptNumber)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestAttempt is null)
            return new PaymentAttemptState(0, false);

        var latestAttemptFailed = await context.PaymentLogs
            .AsNoTracking()
            .AnyAsync(log =>
                log.OrderHeaderId == orderId &&
                log.PaymentGateway == paymentGateway &&
                log.PaymentAttemptNumber == latestAttempt &&
                (((log.EventType == "Webhook" ||
                   log.EventType == "PAYMENT.CAPTURE.DENIED" ||
                   log.EventType == "PAYMENT.AUTHORIZATION.VOIDED" ||
                   log.EventType == "CHECKOUT.ORDER.VOIDED") &&
                  !log.IsSuccess &&
                  log.GatewayResponseCode != "PAYMENT_MISMATCH") ||
                 (log.EventType == "Capture" &&
                  log.GatewayResponseCode != null &&
                  new[] { "DECLINED", "DENIED", "FAILED" }.Contains(log.GatewayResponseCode))),
                cancellationToken);

        return new PaymentAttemptState(latestAttempt.Value, latestAttemptFailed);
    }

    public async Task<bool> SavePaymentAttemptAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        string paymentGateway,
        string paymentAttemptKey,
        int attemptNumber,
        string? paymentOperationId,
        string? providerOrderId,
        string responsePayload,
        CancellationToken cancellationToken)
    {
        var orderId = await GetPaymentOrderIdAsync(
            orderNumber,
            checkoutIdempotencyKey,
            cancellationToken);
        if (orderId is null)
            throw new OrderServiceException(OrderFailure.OrderNotFound, "The order was not found.");

        var now = DateTime.UtcNow;
        var isPending = await context.OrderHeaders.AnyAsync(
            order => order.Id == orderId &&
                     order.OrderStatus == "PendingPayment" &&
                     order.ReservationExpiresAtUtc > now,
            cancellationToken);
        if (!isPending)
            throw new OrderServiceException(
                OrderFailure.ReservationExpired,
                "The payment reservation is no longer active.");

        context.PaymentLogs.Add(new PaymentLog
        {
            OrderHeaderId = orderId,
            OrderNumber = orderNumber,
            PaymentGateway = paymentGateway,
            PaymentAttemptKey = paymentAttemptKey,
            PaymentAttemptNumber = attemptNumber,
            PaymentOperationId = paymentOperationId,
            ProviderOrderId = providerOrderId,
            EventType = "InitPayment",
            GatewayResponseCode = "INITIATED",
            IsSuccess = true,
            RawPayload = responsePayload,
            CreatedAt = now
        });

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (await context.PaymentLogs.AnyAsync(
                    log => log.PaymentGateway == paymentGateway &&
                           log.PaymentAttemptKey == paymentAttemptKey,
                    cancellationToken))
            {
                return false;
            }

            throw;
        }
    }

    public async Task SavePayPalOrderIdAsync(
        string orderNumber,
        string idempotencyKey,
        string providerOrderId,
        CancellationToken cancellationToken)
    {
        var key = NormalizeIdempotencyKey(idempotencyKey);
        if (string.IsNullOrWhiteSpace(providerOrderId) ||
            providerOrderId.Length > FieldLengths.Payment.ProviderOrderId)
        {
            throw new OrderServiceException(
                OrderFailure.IdempotencyConflict,
                "The PayPal order identifier is invalid.");
        }

        var now = DateTime.UtcNow;
        var updated = await context.OrderHeaders
            .Where(order =>
                order.OrderNumber == orderNumber &&
                order.IdempotencyKey == key &&
                order.OrderStatus == "PendingPayment" &&
                order.ReservationExpiresAtUtc > now &&
                order.PaymentMethod != null &&
                order.PaymentMethod.Code == "PAYPAL")
            .ExecuteUpdateAsync(
                update => update.SetProperty(order => order.ExternalId, providerOrderId),
                cancellationToken);

        if (updated == 1)
            return;

        var current = await context.OrderHeaders
            .AsNoTracking()
            .Where(order => order.OrderNumber == orderNumber && order.IdempotencyKey == key)
            .Select(order => new
            {
                order.OrderStatus,
                order.ReservationExpiresAtUtc,
                order.ExternalId,
                PaymentMethodCode = order.PaymentMethod == null ? null : order.PaymentMethod.Code
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (current is null)
            throw new OrderServiceException(OrderFailure.OrderNotFound, "The order was not found.");
        if (current.OrderStatus != "PendingPayment")
            throw new OrderServiceException(OrderFailure.OrderNotPending, "The order is not awaiting payment.");
        if (current.ReservationExpiresAtUtc is not DateTime expiresAt || expiresAt <= now)
            throw new OrderServiceException(OrderFailure.ReservationExpired, "The payment reservation has expired.");
        if (current.PaymentMethodCode != "PAYPAL" || current.ExternalId != providerOrderId)
            throw new OrderServiceException(
                OrderFailure.IdempotencyConflict,
                "The PayPal order identifier could not be associated with this order.");
    }

    public async Task RecordPaymentAttemptAsync(
        string? orderNumber,
        string paymentGateway,
        string eventType,
        bool isSuccess,
        string? responseCode,
        string rawPayload,
        CancellationToken cancellationToken,
        int? paymentAttemptNumber = null,
        string? paymentOperationId = null,
        string? providerOrderId = null)
    {
        var storedOrderNumber = orderNumber is { Length: > 0 } &&
                                orderNumber.Length <= FieldLengths.Order.Number
            ? orderNumber
            : null;
        var orderHeaderId = storedOrderNumber is null
            ? null
            : await context.OrderHeaders
                .Where(order => order.OrderNumber == storedOrderNumber)
                .Select(order => (int?)order.Id)
                .FirstOrDefaultAsync(cancellationToken);

        context.PaymentLogs.Add(new PaymentLog
        {
            OrderHeaderId = orderHeaderId,
            OrderNumber = storedOrderNumber,
            PaymentGateway = paymentGateway,
            PaymentAttemptNumber = paymentAttemptNumber,
            PaymentOperationId = paymentOperationId,
            ProviderOrderId = providerOrderId,
            EventType = eventType,
            IsSuccess = isSuccess,
            GatewayResponseCode = responseCode,
            RawPayload = rawPayload,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task CancelPendingAsync(
        string orderNumber,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new OrderServiceException(OrderFailure.OrderNotFound, "The order was not found.");
        var key = NormalizeIdempotencyKey(idempotencyKey);

        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var order = await context.OrderHeaders
            .AsNoTracking()
            .Where(item => item.OrderNumber == orderNumber && item.IdempotencyKey == key)
            .Select(item => new { item.Id, item.OrderStatus })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            throw new OrderServiceException(OrderFailure.OrderNotFound, "The order was not found.");

        if (order.OrderStatus != "PendingPayment")
            throw new OrderServiceException(OrderFailure.OrderNotPending, "Only pending orders can be cancelled.");

        var cancelled = await context.OrderHeaders
            .Where(item => item.Id == order.Id && item.OrderStatus == "PendingPayment")
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.OrderStatus, "Cancelled")
                .SetProperty(item => item.ReservationExpiresAtUtc, (DateTime?)null),
                cancellationToken);

        if (cancelled == 0)
            throw new OrderServiceException(OrderFailure.OrderNotPending, "Only pending orders can be cancelled.");

        await ReleaseReservedStockAsync(order.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<OrderDetailsDto?> CancelPendingForAdminAsync(
        string orderNumber,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var order = await context.OrderHeaders
            .AsNoTracking()
            .Where(item => item.OrderNumber == orderNumber)
            .Select(item => new { item.Id, item.OrderStatus })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return null;

        if (order.OrderStatus != "PendingPayment")
            throw new OrderServiceException(OrderFailure.OrderNotPending, "Only pending orders can be cancelled.");

        var cancelled = await context.OrderHeaders
            .Where(item => item.Id == order.Id && item.OrderStatus == "PendingPayment")
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.OrderStatus, "Cancelled")
                .SetProperty(item => item.ReservationExpiresAtUtc, (DateTime?)null),
                cancellationToken);

        if (cancelled == 0)
            throw new OrderServiceException(OrderFailure.OrderNotPending, "Only pending orders can be cancelled.");

        await ReleaseReservedStockAsync(order.Id, cancellationToken);
        var response = await LoadOrderResponseAsync(orderNumber, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task ExpirePendingReservationsAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var expiredOrderIds = await context.OrderHeaders
            .AsNoTracking()
            .Where(order =>
                order.OrderStatus == "PendingPayment" &&
                order.ReservationExpiresAtUtc != null &&
                order.ReservationExpiresAtUtc <= now)
            .Select(order => order.Id)
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var orderId in expiredOrderIds)
            await CancelExpiredReservationAsync(orderId, now, cancellationToken);
    }

    public async Task<PaymentNotificationResult> HandlePaymentNotificationAsync(
        VerifiedPaymentNotification notification,
        CancellationToken cancellationToken)
    {
        try
        {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var existingEvent = await context.PaymentLogs
            .AnyAsync(
                log => log.PaymentGateway == notification.PaymentGateway &&
                       log.GatewayEventId == notification.GatewayEventId,
                cancellationToken);
        if (existingEvent)
            return PaymentNotificationResult.Duplicate;

        var order = await context.OrderHeaders
            .AsNoTracking()
            .Include(item => item.Details)
            .FirstOrDefaultAsync(
                item => item.OrderNumber == notification.OrderNumber,
                cancellationToken);

        if (order is null && notification.PaymentGateway == "REDSYS")
        {
            var orderId = await context.PaymentLogs
                .AsNoTracking()
                .Where(log =>
                    log.PaymentGateway == "REDSYS" &&
                    log.EventType == "InitPayment" &&
                    log.PaymentOperationId == notification.OrderNumber &&
                    log.OrderHeaderId != null)
                .Select(log => log.OrderHeaderId)
                .FirstOrDefaultAsync(cancellationToken);

            if (orderId is int linkedOrderId)
            {
                order = await context.OrderHeaders
                    .AsNoTracking()
                    .Include(item => item.Details)
                    .FirstOrDefaultAsync(item => item.Id == linkedOrderId, cancellationToken);
            }
        }

        if (order is null)
        {
            context.PaymentLogs.Add(ToPaymentLog(notification, null, notification.OrderNumber));
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PaymentNotificationResult.UnknownOrder;
        }

        var paymentAttempt = await context.PaymentLogs
            .AsNoTracking()
            .Where(log =>
                log.OrderHeaderId == order.Id &&
                log.PaymentGateway == notification.PaymentGateway &&
                log.EventType == "InitPayment" &&
                (notification.PaymentGateway == "REDSYS"
                    ? log.PaymentOperationId == notification.OrderNumber
                    : notification.ProviderOrderId != null &&
                      log.ProviderOrderId == notification.ProviderOrderId))
            .OrderByDescending(log => log.PaymentAttemptNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var amountMatches = notification.Amount == order.Total;
        var currencyMatches = string.Equals(
            notification.Currency,
            order.Currency,
            StringComparison.OrdinalIgnoreCase);
        if (!amountMatches || !currencyMatches)
        {
            context.PaymentLogs.Add(ToPaymentLog(
                notification,
                order.Id,
                order.OrderNumber,
                paymentAttempt,
                false,
                "PAYMENT_MISMATCH"));
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PaymentNotificationResult.PaymentMismatch;
        }

        if (!notification.IsSuccess)
        {
            context.PaymentLogs.Add(ToPaymentLog(
                notification,
                order.Id,
                order.OrderNumber,
                paymentAttempt,
                false));
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PaymentNotificationResult.Processed;
        }

        var now = DateTime.UtcNow;
        var result = PaymentNotificationResult.Processed;
        var shouldSendReceipt = false;

        if (order.OrderStatus == "PendingPayment" &&
            order.ReservationExpiresAtUtc is DateTime expiresAt &&
            expiresAt > now)
        {
            var paid = await context.OrderHeaders
                .Where(item =>
                    item.Id == order.Id &&
                    item.OrderStatus == "PendingPayment" &&
                    item.ReservationExpiresAtUtc > now)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.OrderStatus, "Paid")
                    .SetProperty(item => item.PaymentTransactionId, notification.PaymentTransactionId),
                    cancellationToken);

            if (paid == 1)
            {
                shouldSendReceipt = true;
            }
            else if (paid == 0)
            {
                var latestStatus = await context.OrderHeaders
                    .AsNoTracking()
                    .Where(item => item.Id == order.Id)
                    .Select(item => item.OrderStatus)
                    .SingleAsync(cancellationToken);
                if (latestStatus == "Cancelled")
                {
                    await MarkPaymentReviewRequiredAsync(
                        order.Id,
                        notification.PaymentTransactionId,
                        cancellationToken);
                    result = PaymentNotificationResult.LatePayment;
                }
            }
        }
        else if (order.OrderStatus == "PendingPayment")
        {
            var expired = await context.OrderHeaders
                .Where(item =>
                    item.Id == order.Id &&
                    item.OrderStatus == "PendingPayment" &&
                    (item.ReservationExpiresAtUtc == null || item.ReservationExpiresAtUtc <= now))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.OrderStatus, "Cancelled")
                    .SetProperty(item => item.PaymentReviewRequired, true)
                    .SetProperty(item => item.ReservationExpiresAtUtc, (DateTime?)null)
                    .SetProperty(item => item.PaymentTransactionId, notification.PaymentTransactionId),
                    cancellationToken);

            if (expired == 1)
            {
                if (order.ReservationExpiresAtUtc is not null)
                    await ReleaseReservedStockAsync(order.Id, cancellationToken);
                result = PaymentNotificationResult.LatePayment;
            }
            else
            {
                var latestStatus = await context.OrderHeaders
                    .AsNoTracking()
                    .Where(item => item.Id == order.Id)
                    .Select(item => item.OrderStatus)
                    .SingleAsync(cancellationToken);
                if (latestStatus == "Cancelled")
                {
                    await MarkPaymentReviewRequiredAsync(order.Id, notification.PaymentTransactionId, cancellationToken);
                    result = PaymentNotificationResult.LatePayment;
                }
            }
        }
        else if (order.OrderStatus == "Cancelled")
        {
            await MarkPaymentReviewRequiredAsync(order.Id, notification.PaymentTransactionId, cancellationToken);
            result = PaymentNotificationResult.LatePayment;
        }

        context.PaymentLogs.Add(ToPaymentLog(
            notification,
            order.Id,
            order.OrderNumber,
            paymentAttempt,
            true));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (shouldSendReceipt)
        {
            var paidOrder = await context.OrderHeaders
                .AsNoTracking()
                .Include(item => item.PaymentMethod)
                .Include(item => item.Details)
                .SingleAsync(item => item.Id == order.Id, cancellationToken);

            await orderEmailService.SendOrderReceiptAsync(
                ToDetailsDto(paidOrder, paidOrder.Details, paidOrder.PaymentMethod!),
                cancellationToken);
        }

        return result;
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            var duplicate = await context.PaymentLogs.AnyAsync(
                log => log.PaymentGateway == notification.PaymentGateway &&
                       log.GatewayEventId == notification.GatewayEventId,
                cancellationToken);
            if (duplicate)
                return PaymentNotificationResult.Duplicate;

            throw;
        }
    }

    private async Task<OrderDetailsDto> CreateOnceAsync(
        CreateOrderRequestDto request,
        string idempotencyKey,
        string requestHash,
        int? customerId,
        string languageCode,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var existing = await context.OrderHeaders
            .AsNoTracking()
            .FirstOrDefaultAsync(order => order.IdempotencyKey == idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != requestHash)
                throw IdempotencyConflict();

            var existingResponse = await LoadOrderResponseAsync(existing.OrderNumber, cancellationToken);
            if (existingResponse is not null)
                return existingResponse;

            throw new InvalidOperationException("The idempotent order exists but could not be loaded.");
        }

        if (customerId is int registeredCustomerId &&
            !await context.Customers.AnyAsync(
                customer => customer.Id == registeredCustomerId && customer.IsActive,
                cancellationToken))
        {
            throw new OrderServiceException(OrderFailure.CustomerUnavailable, "The customer account is unavailable.");
        }

        var paymentMethod = await context.PaymentMethods
            .AsNoTracking()
            .FirstOrDefaultAsync(
                method => method.Id == request.PaymentMethodId && method.IsActive,
                cancellationToken);
        if (paymentMethod is null)
            throw new OrderServiceException(OrderFailure.PaymentMethodUnavailable, "The payment method is unavailable.");

        if (request.Lines.Count == 0 ||
            request.Lines.Select(line => line.ProductId).Distinct().Count() != request.Lines.Count)
        {
            throw new OrderServiceException(OrderFailure.InvalidCatalogData, "The order must contain unique product lines.");
        }

        var productIds = request.Lines.Select(line => line.ProductId).ToArray();
        var products = await context.Products
            .AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .Include(product => product.VatRate)
            .Include(product => product.Translations)
            .Include(product => product.ProductCategory)
            .Include(product => product.SalesUnit)
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        if (products.Count != productIds.Length)
            throw new OrderServiceException(OrderFailure.ProductUnavailable, "One or more products are unavailable.");

        var orderLines = new List<OrderDetail>(request.Lines.Count);
        foreach (var requestedLine in request.Lines)
        {
            if (!products.TryGetValue(requestedLine.ProductId, out var product) ||
                !product.IsActive ||
                product.ProductCategory?.IsActive != true ||
                product.SalesUnit?.IsActive != true ||
                product.VatRate?.IsActive != true ||
                product.StockQuantity < requestedLine.Quantity)
            {
                throw new OrderServiceException(
                    OrderFailure.ProductUnavailable,
                    "One or more products are inactive or do not have enough stock.");
            }

            if (requestedLine.Quantity < 1 ||
                product.Price < 0 ||
                product.VatRate is null ||
                !product.VatRate.IsActive ||
                product.VatRate.Percentage < 0 ||
                product.CoveragePerUnit is <= 0 ||
                product.WeightKg is < 0)
            {
                throw new OrderServiceException(
                    OrderFailure.InvalidCatalogData,
                    "One or more products contain invalid order data.");
            }

            var total = product.Price * requestedLine.Quantity;
            var totalNet = Math.Round(
                total / (1 + product.VatRate.Percentage / 100m),
                2,
                MidpointRounding.AwayFromZero);

            orderLines.Add(new OrderDetail
            {
                ProductId = product.Id,
                ProductSku = product.Sku,
                ProductName = GetTranslation(
                    product.Translations,
                    languageCode,
                    defaultLanguage,
                    translation => translation.Name),
                Quantity = requestedLine.Quantity,
                UnitPrice = product.Price,
                TaxPercentage = product.VatRate.Percentage,
                TotalNet = totalNet,
                TotalTax = total - totalNet,
                Total = total,
                TotalWeightKg = Math.Round(
                    (product.WeightKg ?? 0m) * requestedLine.Quantity,
                    3,
                    MidpointRounding.AwayFromZero),
                TotalSizeM2 = Math.Round(
                    (product.CoveragePerUnit ?? 0m) * requestedLine.Quantity,
                    4,
                    MidpointRounding.AwayFromZero)
            });
        }

        var itemsTotal = orderLines.Sum(line => line.Total);
        var itemsNet = orderLines.Sum(line => line.TotalNet);
        var itemsTax = orderLines.Sum(line => line.TotalTax);
        var totalWeight = orderLines.Sum(line => line.TotalWeightKg);
        var totalSize = orderLines.Sum(line => line.TotalSizeM2);
        var shipping = await shippingQuoteService.GetQuoteAsync(
            request.DeliveryAddress,
            itemsTotal,
            totalWeight,
            languageCode,
            cancellationToken);

        var now = DateTime.UtcNow;
        var order = new OrderHeader
        {
            CustomerId = customerId,
            OrderNumber = await GetNextOrderNumberAsync(now.Year, cancellationToken),
            IdempotencyKey = idempotencyKey,
            RequestHash = requestHash,
            ReservationExpiresAtUtc = now.AddMinutes(checkoutOptions.Value.PaymentReservationMinutes),
            PaymentReviewRequired = false,
            OrderDate = now,
            OrderStatus = "PendingPayment",
            LanguageCode = languageCode,
            Customer = ToEntity(request.Customer),
            Invoice = request.Invoice is null ? null : ToEntity(request.Invoice),
            ContactAddress = request.ContactAddress is null ? null : ToEntity(request.ContactAddress),
            InvoiceAddress = ToEntity(request.InvoiceAddress),
            DeliveryAddress = ToEntity(request.DeliveryAddress),
            PaymentMethodId = paymentMethod.Id,
            Currency = currency,
            TotalNet = itemsNet + shipping.ShippingNet,
            TotalTax = itemsTax + shipping.ShippingTax,
            Total = itemsTotal + shipping.ShippingTotal,
            TotalWeightKg = totalWeight,
            TotalSizeM2 = totalSize,
            ShippingZoneId = shipping.ShippingZoneId,
            ShippingTotalNet = shipping.ShippingNet,
            ShippingTotalTax = shipping.ShippingTax,
            ShippingTotal = shipping.ShippingTotal,
            Details = orderLines
        };

        context.OrderHeaders.Add(order);
        await context.SaveChangesAsync(cancellationToken);

        foreach (var requestedLine in request.Lines)
        {
            var changed = await context.Products
                .Where(product =>
                    product.Id == requestedLine.ProductId &&
                    product.IsActive &&
                    product.StockQuantity >= requestedLine.Quantity &&
                    context.ProductCategories.Any(category =>
                        category.Id == product.ProductCategoryId && category.IsActive) &&
                    context.SalesUnits.Any(unit =>
                        unit.Id == product.SalesUnitId && unit.IsActive) &&
                    context.VatRates.Any(vatRate =>
                        vatRate.Id == product.VatRateId && vatRate.IsActive))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(
                        product => product.StockQuantity,
                        product => product.StockQuantity - requestedLine.Quantity),
                    cancellationToken);

            if (changed != 1)
            {
                throw new OrderServiceException(
                    OrderFailure.ProductUnavailable,
                    "One or more products are inactive or do not have enough stock.");
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return ToDetailsDto(order, order.Details, paymentMethod);
    }

    private async Task<string> GetNextOrderNumberAsync(int year, CancellationToken cancellationToken)
    {
        var counter = await context.OrderNumberCounters
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Year == year, cancellationToken);

        if (counter is null)
        {
            context.OrderNumberCounters.Add(new OrderNumberCounter { Year = year, LastSequence = 0 });
            await context.SaveChangesAsync(cancellationToken);
        }

        var updated = await context.OrderNumberCounters
            .Where(item => item.Year == year)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.LastSequence, item => item.LastSequence + 1),
                cancellationToken);

        if (updated != 1)
            throw new InvalidOperationException($"Could not update the order counter for {year}.");

        var sequence = await context.OrderNumberCounters
            .AsNoTracking()
            .Where(item => item.Year == year)
            .Select(item => item.LastSequence)
            .SingleAsync(cancellationToken);

        if (sequence > MaximumAnnualSequence)
            throw new InvalidOperationException($"The order counter for {year} has reached its limit.");

        return $"{year % 100:D2}{sequence:D10}";
    }

    private async Task<OrderDetailsDto?> LoadOrderResponseAsync(
        string orderNumber,
        CancellationToken cancellationToken)
    {
        var order = await context.OrderHeaders
            .AsNoTracking()
            .Include(item => item.PaymentMethod)
            .Include(item => item.Details)
            .FirstOrDefaultAsync(item => item.OrderNumber == orderNumber, cancellationToken);

        return order?.PaymentMethod is null
            ? null
            : ToDetailsDto(order, order.Details, order.PaymentMethod);
    }

    private async Task CancelExpiredReservationAsync(
        int orderId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var cancelled = await context.OrderHeaders
            .Where(order =>
                order.Id == orderId &&
                order.OrderStatus == "PendingPayment" &&
                order.ReservationExpiresAtUtc != null &&
                order.ReservationExpiresAtUtc <= now)
            .ExecuteUpdateAsync(update => update
                .SetProperty(order => order.OrderStatus, "Cancelled")
                .SetProperty(order => order.ReservationExpiresAtUtc, (DateTime?)null),
                cancellationToken);

        if (cancelled == 1)
            await ReleaseReservedStockAsync(orderId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task ReleaseReservedStockAsync(int orderId, CancellationToken cancellationToken)
    {
        var lines = await context.OrderDetails
            .AsNoTracking()
            .Where(line => line.OrderHeaderId == orderId)
            .Select(line => new { line.ProductId, line.Quantity })
            .ToListAsync(cancellationToken);

        foreach (var line in lines)
        {
            var updated = await context.Products
                .Where(product => product.Id == line.ProductId)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(
                        product => product.StockQuantity,
                        product => product.StockQuantity + line.Quantity),
                    cancellationToken);

            if (updated != 1)
                throw new InvalidOperationException("Reserved stock could not be restored.");
        }
    }

    private Task<int> MarkPaymentReviewRequiredAsync(
        int orderId,
        string? paymentTransactionId,
        CancellationToken cancellationToken) =>
        context.OrderHeaders
            .Where(item => item.Id == orderId && item.OrderStatus == "Cancelled")
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.PaymentReviewRequired, true)
                .SetProperty(item => item.PaymentTransactionId, paymentTransactionId),
                cancellationToken);

    private static PaymentLog ToPaymentLog(
        VerifiedPaymentNotification notification,
        int? orderHeaderId,
        string? storedOrderNumber,
        PaymentLog? paymentAttempt = null,
        bool? isSuccess = null,
        string? responseCodeOverride = null) =>
        new()
        {
            OrderHeaderId = orderHeaderId,
            OrderNumber = storedOrderNumber,
            PaymentGateway = notification.PaymentGateway,
            GatewayEventId = notification.GatewayEventId,
            PaymentAttemptNumber = paymentAttempt?.PaymentAttemptNumber,
            PaymentOperationId = notification.EventType == "InitPayment" &&
                                 notification.PaymentGateway == "REDSYS"
                ? notification.OrderNumber
                : null,
            ProviderOrderId = notification.ProviderOrderId ?? paymentAttempt?.ProviderOrderId,
            EventType = notification.EventType,
            GatewayResponseCode = responseCodeOverride ?? notification.GatewayResponseCode,
            IsSuccess = isSuccess ?? notification.IsSuccess,
            RawPayload = notification.RawPayload,
            CreatedAt = DateTime.UtcNow
        };

    private static string NormalizeIdempotencyKey(string? idempotencyKey)
    {
        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) ||
            key.Length > FieldLengths.Customer.IdempotencyKey ||
            !Regex.IsMatch(key, "^[A-Za-z0-9._:-]+$", RegexOptions.CultureInvariant))
        {
            throw new OrderServiceException(
                OrderFailure.InvalidIdempotencyKey,
                "A valid Idempotency-Key header is required.");
        }

        return key;
    }

    private async Task<int?> GetPaymentOrderIdAsync(
        string orderNumber,
        string? checkoutIdempotencyKey,
        CancellationToken cancellationToken)
    {
        var order = await context.OrderHeaders
            .AsNoTracking()
            .Where(item => item.OrderNumber == orderNumber)
            .Select(item => new
            {
                item.Id,
                item.CustomerId,
                item.IdempotencyKey
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return null;

        if (!string.Equals(
                order.IdempotencyKey,
                NormalizeOptionalIdempotencyKey(checkoutIdempotencyKey),
                StringComparison.Ordinal))
        {
            return null;
        }

        return order.Id;
    }

    private static string? NormalizeOptionalIdempotencyKey(string? idempotencyKey) =>
        string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : NormalizeIdempotencyKey(idempotencyKey);

    private static string ComputeRequestHash(
        CreateOrderRequestDto request,
        int? customerId,
        string languageCode)
    {
        var canonicalRequest = new
        {
            CustomerId = customerId,
            request.Customer,
            request.Invoice,
            request.ContactAddress,
            request.InvoiceAddress,
            request.DeliveryAddress,
            request.PaymentMethodId,
            LanguageCode = languageCode,
            Lines = request.Lines.OrderBy(line => line.ProductId)
                .Select(line => new { line.ProductId, line.Quantity })
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(canonicalRequest);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static OrderServiceException IdempotencyConflict() =>
        new(OrderFailure.IdempotencyConflict, "The Idempotency-Key was already used with a different request.");

    private static FiscalContactInfo ToEntity(FiscalContactDto source) => new()
    {
        FullNameOrCompany = source.FullNameOrCompany.Trim(),
        FirstName = source.FirstName?.Trim(),
        LastName = source.LastName?.Trim(),
        VatNumber = source.VatNumber,
        Email = source.Email,
        Email2 = source.Email2,
        Phone = source.Phone,
        Phone2 = source.Phone2
    };

    private static AddressInfo ToEntity(AddressDto source) => new()
    {
        Street = source.Street.Trim(),
        City = source.City.Trim(),
        PostalCode = source.PostalCode,
        Province = source.Province.Trim(),
        CountryCode = source.CountryCode
    };

    private static OrderDetailsDto ToDetailsDto(
        OrderHeader order,
        IEnumerable<OrderDetail> details,
        PaymentMethod? paymentMethod) =>
        new(
            order.Id,
            order.CustomerId,
            order.OrderNumber,
            order.ExternalId,
            order.ExternalId2,
            ToDateTimeOffset(order.OrderDate),
            order.DeliveryDate is DateTime deliveryDate
                ? ToDateTimeOffset(deliveryDate)
                : null,
            order.OrderStatus,
            order.LanguageCode,
            ToDto(order.Customer),
            order.Invoice is null ? null : ToDto(order.Invoice),
            order.ContactAddress is null ? null : ToDto(order.ContactAddress),
            ToDto(order.InvoiceAddress),
            ToDto(order.DeliveryAddress),
            paymentMethod?.Code ?? string.Empty,
            order.PaymentTransactionId,
            order.Currency,
            order.TotalNet,
            order.TotalTax,
            order.Total,
            order.TotalWeightKg,
            order.TotalSizeM2,
            order.ShippingZoneId,
            order.ShippingTotalNet,
            order.ShippingTotalTax,
            order.ShippingTotal,
            order.PaymentReviewRequired,
            details.Select(line => new OrderLineDto(
                line.ProductId,
                line.ProductSku,
                line.ProductName,
                line.Quantity,
                line.UnitPrice,
                line.TaxPercentage,
                line.TotalNet,
                line.TotalTax,
                line.Total,
                line.TotalWeightKg,
                line.TotalSizeM2)).ToArray());

    private static FiscalContactDto ToDto(FiscalContactInfo source) => new()
    {
        FullNameOrCompany = source.FullNameOrCompany,
        FirstName = source.FirstName,
        LastName = source.LastName,
        VatNumber = source.VatNumber,
        Email = source.Email,
        Email2 = source.Email2,
        Phone = source.Phone,
        Phone2 = source.Phone2
    };

    private static AddressDto ToDto(AddressInfo source) => new()
    {
        Street = source.Street,
        City = source.City,
        PostalCode = source.PostalCode,
        Province = source.Province,
        CountryCode = source.CountryCode
    };

    private static DateTimeOffset ToDateTimeOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static string GetTranslation(
        IEnumerable<ProductTranslation> translations,
        string languageCode,
        string fallbackLanguage,
        Func<ProductTranslation, string> selector)
    {
        var translation = translations.FirstOrDefault(item => item.LanguageCode == languageCode)
            ?? translations.FirstOrDefault(item => item.LanguageCode == fallbackLanguage);
        return translation is null ? string.Empty : selector(translation) ?? string.Empty;
    }

}

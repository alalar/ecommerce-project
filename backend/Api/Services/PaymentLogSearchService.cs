using Api.Data;
using Api.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public interface IPaymentLogSearchService
{
    Task<AdminPageDto<PaymentLogDto>> SearchAsync(PaymentLogSearchRequestDto request, CancellationToken cancellationToken);
}

public sealed class PaymentLogSearchService(AppDbContext context) : IPaymentLogSearchService
{
    public async Task<AdminPageDto<PaymentLogDto>> SearchAsync(
        PaymentLogSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        var offset = AdminPagination.GetOffset(request.Page, request.PageSize);
        if (request.FromUtc is not null && request.ToUtc is not null && request.FromUtc > request.ToUtc)
            throw new AdminApiException(400, "Invalid date range", "FromUtc must be earlier than or equal to ToUtc.");

        var query = context.PaymentLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.OrderNumber))
        {
            var orderNumber = request.OrderNumber.Trim();
            query = query.Where(log => log.OrderNumber == orderNumber);
        }
        if (!string.IsNullOrWhiteSpace(request.PaymentGateway))
            query = query.Where(log => log.PaymentGateway == request.PaymentGateway);
        if (request.FromUtc is DateTimeOffset from)
            query = query.Where(log => log.CreatedAt >= from.UtcDateTime);
        if (request.ToUtc is DateTimeOffset to)
            query = query.Where(log => log.CreatedAt <= to.UtcDateTime);

        var totalCount = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderByDescending(log => log.CreatedAt)
            .ThenByDescending(log => log.Id)
            .Skip(offset)
            .Take(request.PageSize)
            .Select(log => new
            {
                log.Id,
                log.OrderHeaderId,
                log.OrderNumber,
                log.PaymentGateway,
                log.PaymentAttemptNumber,
                log.PaymentOperationId,
                log.ProviderOrderId,
                log.EventType,
                log.GatewayResponseCode,
                log.IsSuccess,
                log.RawPayload,
                log.CreatedAt
            })
            .ToListAsync(cancellationToken);
        var logs = records.Select(log => new PaymentLogDto(
            log.Id,
            log.OrderHeaderId,
            log.OrderNumber,
            log.PaymentGateway,
            log.PaymentAttemptNumber,
            log.PaymentOperationId,
            log.ProviderOrderId,
            log.EventType,
            log.GatewayResponseCode,
            log.IsSuccess,
            log.RawPayload,
            AdminPagination.ToUtcOffset(log.CreatedAt))).ToArray();

        return new AdminPageDto<PaymentLogDto>(request.Page, request.PageSize, totalCount, logs);
    }
}

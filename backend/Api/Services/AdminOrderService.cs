using Api.Data;
using Api.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public interface IAdminOrderService
{
    Task<AdminPageDto<OrderSummaryDto>> SearchAsync(OrderSearchRequestDto request, CancellationToken cancellationToken);
    Task<OrderDetailsDto?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken);
    Task<OrderDetailsDto?> UpdateStatusAsync(string orderNumber, UpdateOrderStatusRequestDto request, CancellationToken cancellationToken);
}

public sealed class AdminOrderService(AppDbContext context, IOrderService orderService) : IAdminOrderService
{
    public async Task<AdminPageDto<OrderSummaryDto>> SearchAsync(
        OrderSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        var offset = AdminPagination.GetOffset(request.Page, request.PageSize);
        if (request.FromUtc is not null && request.ToUtc is not null && request.FromUtc > request.ToUtc)
            throw new AdminApiException(400, "Invalid date range", "FromUtc must be earlier than or equal to ToUtc.");

        var query = context.OrderHeaders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.OrderStatus))
            query = query.Where(order => order.OrderStatus == request.OrderStatus);
        if (!string.IsNullOrWhiteSpace(request.OrderNumber))
        {
            var orderNumber = request.OrderNumber.Trim();
            query = query.Where(order => order.OrderNumber.Contains(orderNumber));
        }
        if (!string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            var email = request.CustomerEmail.Trim().ToLower();
            query = query.Where(order => order.Customer.Email.ToLower() == email);
        }
        if (request.FromUtc is DateTimeOffset from)
            query = query.Where(order => order.OrderDate >= from.UtcDateTime);
        if (request.ToUtc is DateTimeOffset to)
            query = query.Where(order => order.OrderDate <= to.UtcDateTime);

        var totalCount = await query.CountAsync(cancellationToken);
        var orders = await query
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .Skip(offset)
            .Take(request.PageSize)
            .Select(order => new
            {
                order.Id,
                order.OrderNumber,
                order.OrderDate,
                order.OrderStatus,
                order.Currency,
                order.Total,
                PaymentMethodCode = order.PaymentMethod == null ? string.Empty : order.PaymentMethod.Code
            })
            .ToListAsync(cancellationToken);

        var items = orders.Select(order => new OrderSummaryDto(
            order.Id,
            order.OrderNumber,
            AdminPagination.ToUtcOffset(order.OrderDate),
            order.OrderStatus,
            order.Currency,
            order.Total,
            order.PaymentMethodCode)).ToArray();

        return new AdminPageDto<OrderSummaryDto>(request.Page, request.PageSize, totalCount, items);
    }

    public async Task<OrderDetailsDto?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken)
    {
        var order = await LoadOrderAsync(orderNumber, cancellationToken);
        return order is null ? null : ToDetailsDto(order);
    }

    public async Task<OrderDetailsDto?> UpdateStatusAsync(
        string orderNumber,
        UpdateOrderStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.OrderStatus == "Cancelled")
        {
            try
            {
                return await orderService.CancelPendingForAdminAsync(orderNumber, cancellationToken);
            }
            catch (OrderServiceException exception) when (exception.Failure == OrderFailure.OrderNotPending)
            {
                throw new AdminApiException(409, "Order status conflict", "Only a pending order can be cancelled.");
            }
        }

        if (request.OrderStatus == "Paid")
            throw new AdminApiException(409, "Unsafe order transition", "Paid status can only be set by a verified payment notification.");
        if (request.OrderStatus == "PendingPayment")
            throw new AdminApiException(409, "Unsafe order transition", "An order cannot be returned to pending payment.");
        if (request.DeliveryDateUtc is not null && request.OrderStatus != "Delivered")
            throw new AdminApiException(400, "Invalid delivery date", "DeliveryDateUtc may only be set when marking an order delivered.");

        var order = await context.OrderHeaders
            .Include(item => item.PaymentMethod)
            .Include(item => item.Details)
            .FirstOrDefaultAsync(item => item.OrderNumber == orderNumber, cancellationToken);
        if (order is null)
            return null;

        var validTransition = (order.OrderStatus, request.OrderStatus) switch
        {
            ("Paid", "Processing") => true,
            ("Processing", "Shipped") => true,
            ("Shipped", "Delivered") => true,
            _ => false
        };
        if (!validTransition)
            throw new AdminApiException(409, "Order status conflict", "The requested operational status transition is not allowed.");

        var previousStatus = order.OrderStatus;
        var deliveredAt = request.OrderStatus == "Delivered"
            ? request.DeliveryDateUtc?.UtcDateTime ?? DateTime.UtcNow
            : (DateTime?)null;
        order.OrderStatus = request.OrderStatus;
        order.DeliveryDate = deliveredAt;

        var updated = await context.OrderHeaders
            .Where(item => item.Id == order.Id && item.OrderStatus == previousStatus)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.OrderStatus, request.OrderStatus)
                .SetProperty(item => item.DeliveryDate, deliveredAt),
                cancellationToken);
        if (updated == 0)
            throw new AdminApiException(409, "Order status conflict", "The order status changed before this update could be applied.");

        return ToDetailsDto(order);
    }

    private Task<OrderHeader?> LoadOrderAsync(string orderNumber, CancellationToken cancellationToken) =>
        context.OrderHeaders
            .AsNoTracking()
            .Include(order => order.PaymentMethod)
            .Include(order => order.Details)
            .FirstOrDefaultAsync(order => order.OrderNumber == orderNumber, cancellationToken);

    private static OrderDetailsDto ToDetailsDto(OrderHeader order) =>
        new(
            order.Id,
            order.CustomerId,
            order.OrderNumber,
            order.ExternalId,
            order.ExternalId2,
            AdminPagination.ToUtcOffset(order.OrderDate),
            order.DeliveryDate is DateTime deliveryDate ? AdminPagination.ToUtcOffset(deliveryDate) : null,
            order.OrderStatus,
            order.LanguageCode,
            ToDto(order.Customer),
            order.Invoice is null ? null : ToDto(order.Invoice),
            order.ContactAddress is null ? null : ToDto(order.ContactAddress),
            ToDto(order.InvoiceAddress),
            ToDto(order.DeliveryAddress),
            order.PaymentMethod?.Code ?? string.Empty,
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
            order.Details.Select(line => new OrderLineDto(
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
}

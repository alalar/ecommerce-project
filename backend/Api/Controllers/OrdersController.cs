using System.Security.Claims;
using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/orders")]
public sealed class OrdersController(
    IOrderService orderService,
    ILogger<OrdersController> logger) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<OrderDetailsDto>> Create(
        [FromBody] CreateOrderRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        try
        {
            int? customerId = User.IsInRole("Customer") &&
                              int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var authenticatedCustomerId)
                ? authenticatedCustomerId
                : null;

            var response = await orderService.CreateAsync(
                request,
                idempotencyKey,
                customerId,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetByNumber),
                new { orderNumber = response.OrderNumber },
                response);
        }
        catch (OrderServiceException exception)
        {
            return OrderFailureResponse(exception);
        }
        catch (ShippingQuoteException exception)
        {
            if (exception.Failure is ShippingQuoteFailure.AmbiguousZone or
                ShippingQuoteFailure.InvalidZoneConfiguration)
            {
                logger.LogError(exception, "Shipping zone configuration prevented checkout.");
                return Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "Shipping configuration unavailable",
                    detail: "The shipping configuration is ambiguous or invalid; no order was created.");
            }

            var statusCode = exception.Failure switch
            {
                ShippingQuoteFailure.InvalidAddress => StatusCodes.Status400BadRequest,
                ShippingQuoteFailure.NoApplicableZone or ShippingQuoteFailure.NoApplicableRate =>
                    StatusCodes.Status422UnprocessableEntity,
                _ => StatusCodes.Status500InternalServerError
            };

            return Problem(statusCode: statusCode, title: "Shipping unavailable", detail: exception.Message);
        }
    }

    [HttpGet("{orderNumber}")]
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetByNumber(
        string orderNumber,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await orderService.GetByNumberAsync(
                orderNumber,
                idempotencyKey,
                cancellationToken);

            return response is null ? NotFound() : Ok(response);
        }
        catch (OrderServiceException)
        {
            return NotFound();
        }
    }

    [HttpPost("{orderNumber}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(
        string orderNumber,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        try
        {
            await orderService.CancelPendingAsync(orderNumber, idempotencyKey, cancellationToken);
            return NoContent();
        }
        catch (OrderServiceException exception)
        {
            var statusCode = exception.Failure switch
            {
                OrderFailure.OrderNotFound or OrderFailure.InvalidIdempotencyKey =>
                    StatusCodes.Status404NotFound,
                OrderFailure.OrderNotPending => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status500InternalServerError
            };

            return Problem(statusCode: statusCode, title: "Order could not be cancelled", detail: exception.Message);
        }
    }

    private ActionResult<OrderDetailsDto> OrderFailureResponse(OrderServiceException exception)
    {
        var (statusCode, title) = exception.Failure switch
        {
            OrderFailure.InvalidIdempotencyKey =>
                (StatusCodes.Status400BadRequest, "Invalid Idempotency-Key"),
            OrderFailure.IdempotencyConflict =>
                (StatusCodes.Status409Conflict, "Idempotency conflict"),
            OrderFailure.PaymentMethodUnavailable =>
                (StatusCodes.Status422UnprocessableEntity, "Payment method unavailable"),
            OrderFailure.CustomerUnavailable =>
                (StatusCodes.Status401Unauthorized, "Customer unavailable"),
            OrderFailure.ProductUnavailable =>
                (StatusCodes.Status409Conflict, "Product unavailable"),
            OrderFailure.InvalidCatalogData =>
                (StatusCodes.Status422UnprocessableEntity, "Invalid product data"),
            _ => (StatusCodes.Status500InternalServerError, "Order could not be created")
        };

        return Problem(statusCode: statusCode, title: title, detail: exception.Message);
    }
}

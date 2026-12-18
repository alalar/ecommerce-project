using System.Globalization;
using System.Security.Claims;
using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentController(IPaymentProcessingService paymentProcessingService) : ControllerBase
{
    [HttpPost("initiate")]
    [EndpointSummary("Initiate a payment attempt")]
    [EndpointDescription(
        "Resolves the order by orderNumber. Idempotency-Key identifies the payment attempt; Checkout-Idempotency-Key authorizes access to the order.")]
    [ProducesResponseType<InitiatePaymentResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Initiate(
        [FromBody] InitiatePaymentRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromHeader(Name = "Checkout-Idempotency-Key")] string? checkoutIdempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem("The customer identity is invalid.");

        try
        {
            var response = await paymentProcessingService.InitiateAsync(
                request,
                idempotencyKey,
                checkoutIdempotencyKey,
                customerId,
                cancellationToken);
            return Ok(response);
        }
        catch (PaymentProcessingException exception)
        {
            return ProcessingFailure(exception);
        }
    }

    [HttpPost("{orderNumber}/paypal/capture")]
    [EndpointSummary("Capture an approved PayPal order")]
    [EndpointDescription(
        "Captures the PayPal order associated with the selected payment attempt. Idempotency-Key identifies that attempt and Checkout-Idempotency-Key authorizes access to the order.")]
    [ProducesResponseType<PayPalCaptureResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CapturePayPal(
        string orderNumber,
        [FromBody] PayPalCaptureRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromHeader(Name = "Checkout-Idempotency-Key")] string? checkoutIdempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem("The customer identity is invalid.");

        try
        {
            var response = await paymentProcessingService.CapturePayPalAsync(
                orderNumber,
                request,
                idempotencyKey,
                checkoutIdempotencyKey,
                customerId,
                cancellationToken);
            return Ok(response);
        }
        catch (PaymentProcessingException exception)
        {
            return ProcessingFailure(exception);
        }
    }

    private bool TryGetCustomerId(out int? customerId)
    {
        customerId = null;
        if (User.Identity?.IsAuthenticated != true || !User.IsInRole("Customer"))
            return true;

        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (int.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedId) && parsedId > 0)
        {
            customerId = parsedId;
            return true;
        }

        return false;
    }

    private IActionResult ProcessingFailure(PaymentProcessingException exception)
    {
        var (statusCode, title) = exception.Failure switch
        {
            PaymentProcessingFailure.InvalidRequest =>
                (StatusCodes.Status400BadRequest, "Invalid payment request"),
            PaymentProcessingFailure.OrderNotFound =>
                (StatusCodes.Status404NotFound, "Order not found"),
            PaymentProcessingFailure.CustomerMismatch =>
                (StatusCodes.Status403Forbidden, "Order access denied"),
            PaymentProcessingFailure.OrderConflict =>
                (StatusCodes.Status409Conflict, "Payment cannot be processed"),
            PaymentProcessingFailure.ProviderUnavailable =>
                (StatusCodes.Status503ServiceUnavailable, "Payment provider unavailable"),
            _ => (StatusCodes.Status500InternalServerError, "Payment processing failed")
        };

        return Problem(statusCode: statusCode, title: title, detail: exception.Message);
    }

    private ObjectResult UnauthorizedProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Customer authentication required", detail: detail);
}

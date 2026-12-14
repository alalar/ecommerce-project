using System.Text.Json;
using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/payments/webhooks")]
public sealed class PaymentNotificationsController(
    IPaymentNotificationVerifier verifier,
    IOrderService orderService) : ControllerBase
{
    [HttpPost("redsys")]
    [Consumes("application/x-www-form-urlencoded")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Redsys(
        [FromForm] RedsysNotificationDto notification,
        CancellationToken cancellationToken)
    {
        try
        {
            var verified = await verifier.VerifyRedsysAsync(notification, cancellationToken);
            await orderService.HandlePaymentNotificationAsync(verified, cancellationToken);
            return Content("OK", "text/plain");
        }
        catch (PaymentVerificationException exception)
        {
            return VerificationFailure(exception);
        }
    }

    [HttpPost("paypal")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> PayPal(
        [FromBody] JsonElement notification,
        CancellationToken cancellationToken)
    {
        var headers = new PayPalWebhookHeadersDto(
            Request.Headers["PAYPAL-AUTH-ALGO"].ToString(),
            Request.Headers["PAYPAL-CERT-URL"].ToString(),
            Request.Headers["PAYPAL-TRANSMISSION-ID"].ToString(),
            Request.Headers["PAYPAL-TRANSMISSION-SIG"].ToString(),
            Request.Headers["PAYPAL-TRANSMISSION-TIME"].ToString());

        try
        {
            var verified = await verifier.VerifyPayPalAsync(
                new PayPalWebhookPayloadDto { Event = notification },
                headers,
                cancellationToken);
            var result = await orderService.HandlePaymentNotificationAsync(verified, cancellationToken);
            return Ok(new { received = true, result = result.ToString() });
        }
        catch (PaymentVerificationException exception)
        {
            return VerificationFailure(exception);
        }
    }

    private IActionResult VerificationFailure(PaymentVerificationException exception)
    {
        var (statusCode, title) = exception.Failure switch
        {
            PaymentVerificationFailure.InvalidNotification =>
                (StatusCodes.Status400BadRequest, "Invalid payment notification"),
            PaymentVerificationFailure.InvalidSignature =>
                (StatusCodes.Status401Unauthorized, "Invalid payment signature"),
            PaymentVerificationFailure.ConfigurationUnavailable =>
                (StatusCodes.Status503ServiceUnavailable, "Payment verification unavailable"),
            _ => (StatusCodes.Status500InternalServerError, "Payment verification failed")
        };

        return Problem(statusCode: statusCode, title: title, detail: exception.Message);
    }
}

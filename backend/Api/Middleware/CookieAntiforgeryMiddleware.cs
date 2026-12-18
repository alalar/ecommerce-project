using System.Net.Http.Headers;
using Microsoft.AspNetCore.Antiforgery;

namespace Api.Middleware;

public sealed class CookieAntiforgeryMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        if (!RequiresAntiforgeryValidation(context))
        {
            await next(context);
            return;
        }

        if (!await antiforgery.IsRequestValidAsync(context))
        {
            await Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "CSRF token validation failed",
                    detail: "A valid X-CSRF-TOKEN header is required for this request.")
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    private static bool RequiresAntiforgeryValidation(HttpContext context)
    {
        if (context.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE"))
        {
            return false;
        }

        if (IsSignedPaymentWebhook(context.Request.Path))
            return false;

        return context.User.Identity?.IsAuthenticated != true ||
               !HasBearerAuthorization(context);
    }

    private static bool IsSignedPaymentWebhook(PathString path) =>
        string.Equals(path.Value, "/api/v1/payments/webhooks/redsys", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path.Value, "/api/v1/payments/webhooks/paypal", StringComparison.OrdinalIgnoreCase);

    private static bool HasBearerAuthorization(HttpContext context) =>
        AuthenticationHeaderValue.TryParse(
            context.Request.Headers["Authorization"],
            out var authorization) &&
        string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase);
}

using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthenticationController(
    IAuthenticationService authenticationService,
    IAntiforgery antiforgery,
    IOptions<AuthCookieOptions> authCookieOptions,
    IWebHostEnvironment environment) : ControllerBase
{
    private const string CsrfCookieName = "XSRF-TOKEN";

    [HttpPost("customers/register")]
    [ProducesResponseType<AuthTokenDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokenDto>> RegisterCustomer(
        [FromBody] CustomerRegistrationRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await authenticationService.RegisterCustomerAsync(request, cancellationToken);
            SetSessionCookie(response);
            return Created("/api/v1/customers/me", response);
        }
        catch (AuthenticationServiceException exception)
            when (exception.Failure == AuthenticationFailure.DuplicateEmail)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Email already registered",
                detail: "An account with this email already exists.");
        }
    }

    [HttpPost("customers/login")]
    [ProducesResponseType<AuthTokenDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenDto>> LoginCustomer(
        [FromBody] CustomerLoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var response = await authenticationService.LoginCustomerAsync(request, cancellationToken);
        if (response is null)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Authentication failed",
                detail: "The email or password is invalid.");
        }

        SetSessionCookie(response);
        return Ok(response);
    }

    [HttpPost("admin/login")]
    [ProducesResponseType<AuthTokenDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenDto>> LoginAdmin(
        [FromBody] AdminLoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var response = await authenticationService.LoginAdminAsync(request, cancellationToken);
        if (response is null)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Authentication failed",
                detail: "The email or password is invalid.");
        }

        SetSessionCookie(response);
        return Ok(response);
    }

    [HttpGet("csrf")]
    [AllowAnonymous]
    [EndpointSummary("Get a CSRF request token")]
    [EndpointDescription("Creates the antiforgery cookie and returns a request token for cookie-authenticated mutations.")]
    [ProducesResponseType<CsrfTokenDto>(StatusCodes.Status200OK)]
    public ActionResult<CsrfTokenDto> GetCsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        if (string.IsNullOrWhiteSpace(tokens.RequestToken))
            throw new InvalidOperationException("The antiforgery request token could not be created.");

        Response.Headers.CacheControl = "no-store";
        Response.Cookies.Append(
            CsrfCookieName,
            tokens.RequestToken,
            CreateCookieOptions(httpOnly: false));

        return Ok(new CsrfTokenDto(tokens.RequestToken));
    }

    [HttpPost("logout")]
    [Authorize]
    [EndpointSummary("Log out the current user")]
    [EndpointDescription("Expires the HttpOnly session cookie and removes the readable CSRF request-token cookie.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public IActionResult Logout()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Cookies.Delete(
            authCookieOptions.Value.CookieName,
            CreateCookieOptions(httpOnly: true));
        Response.Cookies.Delete(
            CsrfCookieName,
            CreateCookieOptions(httpOnly: false));

        return NoContent();
    }

    private void SetSessionCookie(AuthTokenDto response)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Cookies.Append(
            authCookieOptions.Value.CookieName,
            response.AccessToken,
            CreateCookieOptions(httpOnly: true, response.ExpiresAtUtc));
    }

    private CookieOptions CreateCookieOptions(bool httpOnly, DateTimeOffset? expiresAtUtc = null)
    {
        var options = new CookieOptions
        {
            HttpOnly = httpOnly,
            Secure = !environment.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        };
        if (expiresAtUtc is not null)
            options.Expires = expiresAtUtc;

        return options;
    }
}

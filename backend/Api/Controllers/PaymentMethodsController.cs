using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/payment-methods")]
public sealed class PublicPaymentMethodsController(
    IPaymentMethodManagementService service,
    IOptions<LocalizationOptions> localizationOptions) : ControllerBase
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PublicPaymentMethodDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<PublicPaymentMethodDto>>> GetActive(
        [FromQuery] string? languageCode = null,
        CancellationToken cancellationToken = default)
    {
        var language = (languageCode ?? defaultLanguage).Trim().ToLowerInvariant();
        if (language is not ("es" or "en"))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid languageCode",
                Detail = "Supported language codes are 'es' and 'en'.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        return Ok(await service.GetActiveAsync(language, cancellationToken));
    }
}

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/v1/admin/payment-methods")]
public sealed class PaymentMethodsController(IPaymentMethodManagementService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PaymentMethodDto>>> GetAll(CancellationToken ct) =>
        Ok(await service.GetAllAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentMethodDto>> GetById(int id, CancellationToken ct)
    {
        var result = await service.GetByIdAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<PaymentMethodDto>> Create(PaymentMethodUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PaymentMethodDto>> Update(int id, PaymentMethodUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.UpdateAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct) =>
        await service.DeactivateAsync(id, ct) ? NoContent() : NotFound();

    private ObjectResult ResourceProblem(ManagementResourceException exception) =>
        Problem(statusCode: exception.StatusCode, title: "Payment method management request failed", detail: exception.Message);
}

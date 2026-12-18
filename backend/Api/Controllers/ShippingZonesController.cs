using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/v1/admin/shipping-zones")]
public sealed class ShippingZonesController(IShippingZoneManagementService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShippingZoneDto>>> GetAll(CancellationToken ct) =>
        Ok(await service.GetAllAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ShippingZoneDto>> GetById(int id, CancellationToken ct)
    {
        var result = await service.GetByIdAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ShippingZoneDto>> Create(ShippingZoneUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ShippingZoneDto>> Update(int id, ShippingZoneUpsertRequestDto request, CancellationToken ct)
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
        Problem(statusCode: exception.StatusCode, title: "Shipping zone management request failed", detail: exception.Message);
}

[ApiController]
[AllowAnonymous]
[Route("api/v1/shipping")]
public sealed class ShippingQuoteController(
    IShippingQuoteService service,
    IOptions<LocalizationOptions> localizationOptions) : ControllerBase
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    [HttpPost("quote")]
    [ProducesResponseType<ShippingQuoteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ShippingQuoteDto>> GetQuote(
        ShippingQuoteRequestDto request,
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

        try
        {
            var result = await service.GetQuoteAsync(
                request.DeliveryAddress, request.ItemsTotal, request.TotalWeightKg, language, cancellationToken);
            return Ok(result);
        }
        catch (ShippingQuoteException e)
        {
            var statusCode = e.Failure switch
            {
                ShippingQuoteFailure.InvalidAddress => StatusCodes.Status400BadRequest,
                ShippingQuoteFailure.NoApplicableZone or ShippingQuoteFailure.NoApplicableRate =>
                    StatusCodes.Status422UnprocessableEntity,
                _ => StatusCodes.Status503ServiceUnavailable
            };
            return Problem(statusCode: statusCode, title: "Shipping quote unavailable", detail: e.Message);
        }
    }
}

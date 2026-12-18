using System.Globalization;
using System.Security.Claims;
using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/v1/customers/me")]
public sealed class CustomerAccountController(
    ICustomerAccountService customerAccountService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CustomerProfileDto>> GetProfile(CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem();

        var profile = await customerAccountService.GetProfileAsync(customerId, cancellationToken);
        return profile is null ? UnauthorizedProblem() : Ok(profile);
    }

    [HttpPut]
    [ProducesResponseType<CustomerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CustomerProfileDto>> UpdateProfile(
        [FromBody] UpdateCustomerProfileRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem();

        var profile = await customerAccountService.UpdateProfileAsync(customerId, request, cancellationToken);
        return profile is null ? UnauthorizedProblem() : Ok(profile);
    }

    [HttpGet("addresses")]
    [ProducesResponseType<IReadOnlyList<CustomerAddressDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<CustomerAddressDto>>> GetAddresses(
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem();

        var addresses = await customerAccountService.GetAddressesAsync(customerId, cancellationToken);
        return addresses is null ? UnauthorizedProblem() : Ok(addresses);
    }

    [HttpPost("addresses")]
    [ProducesResponseType<CustomerAddressDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CustomerAddressDto>> CreateAddress(
        [FromBody] CreateCustomerAddressRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem();

        var address = await customerAccountService.CreateAddressAsync(customerId, request, cancellationToken);
        return address is null
            ? UnauthorizedProblem()
            : Created($"/api/v1/customers/me/addresses/{address.Id}", address);
    }

    [HttpPut("addresses/{addressId:int}")]
    [ProducesResponseType<CustomerAddressDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerAddressDto>> UpdateAddress(
        int addressId,
        [FromBody] UpdateCustomerAddressRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem();

        var address = await customerAccountService.UpdateAddressAsync(
            customerId, addressId, request, cancellationToken);
        return address is null
            ? NotFoundProblem()
            : Ok(address);
    }

    [HttpDelete("addresses/{addressId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAddress(int addressId, CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
            return UnauthorizedProblem();

        return await customerAccountService.DeleteAddressAsync(customerId, addressId, cancellationToken)
            ? NoContent()
            : NotFoundProblem();
    }

    private bool TryGetCustomerId(out int customerId)
    {
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                      User.FindFirstValue("sub");
        return int.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out customerId) &&
               customerId > 0;
    }

    private ObjectResult UnauthorizedProblem() =>
        Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Customer account unavailable",
            detail: "The authenticated customer account is unavailable.");

    private ObjectResult NotFoundProblem() =>
        Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Address not found",
            detail: "The requested address was not found.");
}

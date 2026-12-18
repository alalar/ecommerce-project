using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/v1/admin/orders")]
public sealed class AdminOrdersController(IAdminOrderService orderService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AdminPageDto<OrderSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminPageDto<OrderSummaryDto>>> Search(
        [FromQuery] OrderSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await orderService.SearchAsync(request, cancellationToken));
        }
        catch (AdminApiException exception)
        {
            return Problem(statusCode: exception.StatusCode, title: exception.Title, detail: exception.Message);
        }
    }

    [HttpGet("{orderNumber}")]
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetByNumber(
        string orderNumber,
        CancellationToken cancellationToken)
    {
        var order = await orderService.GetByNumberAsync(orderNumber, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPut("{orderNumber}/status")]
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDetailsDto>> UpdateStatus(
        string orderNumber,
        [FromBody] UpdateOrderStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var order = await orderService.UpdateStatusAsync(orderNumber, request, cancellationToken);
            return order is null ? NotFound() : Ok(order);
        }
        catch (AdminApiException exception)
        {
            return Problem(statusCode: exception.StatusCode, title: exception.Title, detail: exception.Message);
        }
    }
}

using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/v1/admin/payment-logs")]
public sealed class AdminPaymentLogsController(IPaymentLogSearchService paymentLogService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AdminPageDto<PaymentLogDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminPageDto<PaymentLogDto>>> Search(
        [FromQuery] PaymentLogSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await paymentLogService.SearchAsync(request, cancellationToken));
        }
        catch (AdminApiException exception)
        {
            return Problem(statusCode: exception.StatusCode, title: exception.Title, detail: exception.Message);
        }
    }
}

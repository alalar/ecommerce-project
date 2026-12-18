using System.Security.Claims;
using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/v1/admin/users")]
public sealed class AdminUsersController(IAdminUserService userService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AdminPageDto<AdminUserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminPageDto<AdminUserDto>>> Search(
        [FromQuery] AdminUserSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await userService.SearchAsync(request, cancellationToken));
        }
        catch (AdminApiException exception)
        {
            return Problem(statusCode: exception.StatusCode, title: exception.Title, detail: exception.Message);
        }
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var user = await userService.GetByIdAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPost]
    [Authorize(Roles = "SuperAdmin")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> Create(
        [FromBody] CreateAdminUserRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await userService.CreateAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
        }
        catch (AdminApiException exception)
        {
            return Problem(statusCode: exception.StatusCode, title: exception.Title, detail: exception.Message);
        }
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "SuperAdmin")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> Update(
        int id,
        [FromBody] UpdateAdminUserRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await userService.UpdateAsync(
                id,
                request,
                GetActorId(),
                GetActorEmail(),
                cancellationToken);
            return user is null ? NotFound() : Ok(user);
        }
        catch (AdminApiException exception)
        {
            return Problem(statusCode: exception.StatusCode, title: exception.Title, detail: exception.Message);
        }
    }

    [HttpPut("{id:int}/password")]
    [Authorize(Roles = "SuperAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        int id,
        [FromBody] ResetAdminPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var updated = await userService.ResetPasswordAsync(id, request.NewPassword, cancellationToken);
        return updated ? NoContent() : NotFound();
    }

    private int? GetActorId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return int.TryParse(value, out var id) ? id : null;
    }

    private string? GetActorEmail() =>
        User.FindFirstValue(ClaimTypes.Email) ??
        User.FindFirstValue("email") ??
        User.Identity?.Name;
}

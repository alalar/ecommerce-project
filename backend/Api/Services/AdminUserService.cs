using Api.Data;
using Api.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

public interface IAdminUserService
{
    Task<AdminPageDto<AdminUserDto>> SearchAsync(AdminUserSearchRequestDto request, CancellationToken cancellationToken);
    Task<AdminUserDto?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<AdminUserDto> CreateAsync(CreateAdminUserRequestDto request, CancellationToken cancellationToken);
    Task<AdminUserDto?> UpdateAsync(
        int id,
        UpdateAdminUserRequestDto request,
        int? actorId,
        string? actorEmail,
        CancellationToken cancellationToken);
    Task<bool> ResetPasswordAsync(int id, string newPassword, CancellationToken cancellationToken);
}

public sealed class AdminUserService(AppDbContext context) : IAdminUserService
{
    private readonly PasswordHasher<AdminUser> passwordHasher = new();

    public async Task<AdminPageDto<AdminUserDto>> SearchAsync(
        AdminUserSearchRequestDto request,
        CancellationToken cancellationToken)
    {
        var offset = AdminPagination.GetOffset(request.Page, request.PageSize);
        var query = context.AdminUsers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            query = query.Where(user =>
                user.Email.ToLower().Contains(search) ||
                user.FullName.ToLower().Contains(search));
        }
        if (!string.IsNullOrWhiteSpace(request.Role))
            query = query.Where(user => user.Role == request.Role);
        if (request.IsActive is bool isActive)
            query = query.Where(user => user.IsActive == isActive);

        var totalCount = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(user => user.Email)
            .ThenBy(user => user.Id)
            .Skip(offset)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new AdminPageDto<AdminUserDto>(
            request.Page,
            request.PageSize,
            totalCount,
            users.Select(ToDto).ToArray());
    }

    public async Task<AdminUserDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var user = await context.AdminUsers.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return user is null ? null : ToDto(user);
    }

    public async Task<AdminUserDto> CreateAsync(CreateAdminUserRequestDto request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await context.AdminUsers.AnyAsync(user => user.Email.ToLower() == email, cancellationToken))
            throw new AdminApiException(409, "Admin user already exists", "An admin user with this email already exists.");

        var user = new AdminUser
        {
            Email = email,
            FullName = request.FullName.Trim(),
            Role = request.Role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        context.AdminUsers.Add(user);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (await context.AdminUsers.AnyAsync(user => user.Email.ToLower() == email, cancellationToken))
                throw new AdminApiException(409, "Admin user already exists", "An admin user with this email already exists.");

            throw;
        }

        return ToDto(user);
    }

    public async Task<AdminUserDto?> UpdateAsync(
        int id,
        UpdateAdminUserRequestDto request,
        int? actorId,
        string? actorEmail,
        CancellationToken cancellationToken)
    {
        var user = await context.AdminUsers.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
            return null;

        var email = request.Email.Trim().ToLowerInvariant();
        var isSelf = actorId == user.Id ||
                     (!string.IsNullOrWhiteSpace(actorEmail) &&
                      string.Equals(actorEmail, user.Email, StringComparison.OrdinalIgnoreCase));
        if (isSelf && (!request.IsActive || request.Role != user.Role))
            throw new AdminApiException(409, "Self-protection", "You cannot deactivate or change the role of your own admin account.");

        if (user.IsActive &&
            user.Role == "SuperAdmin" &&
            (!request.IsActive || request.Role != "SuperAdmin") &&
            await context.AdminUsers.CountAsync(
                item => item.IsActive && item.Role == "SuperAdmin",
                cancellationToken) == 1)
        {
            throw new AdminApiException(
                409,
                "Last super administrator",
                "The last active SuperAdmin account cannot be deactivated or demoted.");
        }

        if (await context.AdminUsers.AnyAsync(
                item => item.Id != id && item.Email.ToLower() == email,
                cancellationToken))
            throw new AdminApiException(409, "Admin user already exists", "An admin user with this email already exists.");

        user.Email = email;
        user.FullName = request.FullName.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (await context.AdminUsers.AnyAsync(
                    item => item.Id != id && item.Email.ToLower() == email,
                    cancellationToken))
            {
                throw new AdminApiException(409, "Admin user already exists", "An admin user with this email already exists.");
            }

            throw;
        }

        return ToDto(user);
    }

    public async Task<bool> ResetPasswordAsync(int id, string newPassword, CancellationToken cancellationToken)
    {
        var user = await context.AdminUsers.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
            return false;

        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static AdminUserDto ToDto(AdminUser user) =>
        new(
            user.Id,
            user.Email,
            user.FullName,
            user.Role,
            user.IsActive,
            AdminPagination.ToUtcOffset(user.CreatedAt),
            user.LastLoginAt is DateTime lastLogin ? AdminPagination.ToUtcOffset(lastLogin) : null);
}

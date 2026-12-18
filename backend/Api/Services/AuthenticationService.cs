using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Api.Constants;
using Api.Data;
using Api.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Api.Services;

public sealed class AuthenticationService(
    AppDbContext context,
    IConfiguration configuration,
    IOptions<LocalizationOptions> localizationOptions) : IAuthenticationService
{
    private static readonly PasswordHasher<Customer> CustomerPasswordHasher = new();
    private static readonly PasswordHasher<AdminUser> AdminPasswordHasher = new();
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    public async Task<AuthTokenDto> RegisterCustomerAsync(
        CustomerRegistrationRequestDto request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        if (await context.Customers.AnyAsync(
                customer => customer.Email.ToLower() == email,
                cancellationToken))
        {
            throw new AuthenticationServiceException(AuthenticationFailure.DuplicateEmail);
        }

        var customer = new Customer
        {
            Email = email,
            FiscalInfo = MapFiscalInfo(request.FiscalInfo),
            PreferredLanguage = request.PreferredLanguage ?? defaultLanguage,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        customer.PasswordHash = CustomerPasswordHasher.HashPassword(customer, request.Password);

        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            context.Customers.Add(customer);
            await context.SaveChangesAsync(cancellationToken);

            await context.OrderHeaders
                .Where(order => order.CustomerId == null && order.Customer.Email.ToLower() == email)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(order => order.CustomerId, customer.Id),
                    cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (await context.Customers.AnyAsync(
                    existing => existing.Email.ToLower() == email,
                    cancellationToken))
            {
                throw new AuthenticationServiceException(AuthenticationFailure.DuplicateEmail);
            }

            throw;
        }

        return CreateToken(
            customer.Id,
            customer.Email,
            "Customer",
            customer.FiscalInfo.FullNameOrCompany);
    }

    public async Task<AuthTokenDto?> LoginCustomerAsync(
        CustomerLoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var customer = await context.Customers
            .FirstOrDefaultAsync(item => item.Email.ToLower() == email, cancellationToken);

        if (customer is null || !customer.IsActive)
            return null;

        var verification = CustomerPasswordHasher.VerifyHashedPassword(
            customer,
            customer.PasswordHash,
            request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return null;

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            customer.PasswordHash = CustomerPasswordHasher.HashPassword(customer, request.Password);
        }

        customer.LastLoginAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        return CreateToken(customer.Id, customer.Email, "Customer", customer.FiscalInfo.FullNameOrCompany);
    }

    public async Task<AuthTokenDto?> LoginAdminAsync(
        AdminLoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var admin = await context.AdminUsers
            .FirstOrDefaultAsync(item => item.Email.ToLower() == email, cancellationToken);

        if (admin is null || !admin.IsActive ||
            admin.Role is not ("Admin" or "SuperAdmin"))
        {
            return null;
        }

        var verification = AdminPasswordHasher.VerifyHashedPassword(
            admin,
            admin.PasswordHash,
            request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return null;

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            admin.PasswordHash = AdminPasswordHasher.HashPassword(admin, request.Password);
        }

        admin.LastLoginAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        return CreateToken(admin.Id, admin.Email, admin.Role, admin.FullName);
    }

    private AuthTokenDto CreateToken(int id, string email, string role, string? fullName)
    {
        var secret = configuration["Jwt:Secret"];
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(secret) ||
            string.IsNullOrWhiteSpace(issuer) ||
            string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("JWT issuer, audience, and secret must be configured.");
        }

        var lifetimeMinutes = configuration.GetValue<int>("Jwt:ExpirationMinutes");
        var issuedAt = DateTimeOffset.UtcNow;
        var expiresAt = issuedAt.AddMinutes(lifetimeMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.NameIdentifier, id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, email),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            issuedAt.UtcDateTime,
            expiresAt.UtcDateTime,
            credentials);

        return new AuthTokenDto(
            new JwtSecurityTokenHandler().WriteToken(token),
            "Bearer",
            expiresAt,
            new AuthenticatedUserDto(id, email, role, fullName));
    }

    private static FiscalContactInfo MapFiscalInfo(FiscalContactDto source) => new()
    {
        FullNameOrCompany = source.FullNameOrCompany.Trim(),
        FirstName = source.FirstName?.Trim(),
        LastName = source.LastName?.Trim(),
        VatNumber = source.VatNumber,
        Email = NormalizeEmail(source.Email),
        Email2 = source.Email2,
        Phone = source.Phone,
        Phone2 = source.Phone2
    };

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}

public interface IAuthenticationService
{
    Task<AuthTokenDto> RegisterCustomerAsync(
        CustomerRegistrationRequestDto request,
        CancellationToken cancellationToken);

    Task<AuthTokenDto?> LoginCustomerAsync(
        CustomerLoginRequestDto request,
        CancellationToken cancellationToken);

    Task<AuthTokenDto?> LoginAdminAsync(
        AdminLoginRequestDto request,
        CancellationToken cancellationToken);
}

public enum AuthenticationFailure
{
    DuplicateEmail
}

public sealed class AuthenticationServiceException(AuthenticationFailure failure)
    : Exception(failure == AuthenticationFailure.DuplicateEmail
        ? "An account with this email already exists."
        : "Authentication request failed.")
{
    public AuthenticationFailure Failure { get; } = failure;
}

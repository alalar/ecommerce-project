using System.Text;
using Api.Data;
using Api.Middleware;
using Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        var components = document.Components ??= new();
        components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "JWT access token."
        };
        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAuthorizeData>().Any() &&
            !metadata.OfType<IAllowAnonymous>().Any())
        {
            var securityRequirements = operation.Security ??= [];
            securityRequirements.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
            });
        }

        return Task.CompletedTask;
    });
});
builder.Services.AddProblemDetails();
builder.Services
    .AddOptions<LocalizationOptions>()
    .BindConfiguration(LocalizationOptions.SectionName)
    .Validate(options => options.DefaultLanguage is "es" or "en", "Localization:DefaultLanguage must be 'es' or 'en'.")
    .ValidateOnStart();
builder.Services
    .AddOptions<StoreOptions>()
    .BindConfiguration(StoreOptions.SectionName)
    .Validate(
        options => options.Currency.Length == 3 && options.Currency.All(character => character is >= 'A' and <= 'Z'),
        "Store:Currency must be a three-letter uppercase currency code.")
    .ValidateOnStart();
builder.Services
    .AddOptions<CheckoutOptions>()
    .BindConfiguration(CheckoutOptions.SectionName)
    .Validate(options => options.PaymentReservationMinutes > 0, "PaymentReservationMinutes must be greater than zero.")
    .Validate(
        options => options.ReservationCleanupIntervalSeconds > 0,
        "ReservationCleanupIntervalSeconds must be greater than zero.")
    .ValidateOnStart();
builder.Services
    .AddOptions<AuthCookieOptions>()
    .BindConfiguration(AuthCookieOptions.SectionName)
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.CookieName) && options.CookieName.Length <= 128,
        "Jwt:CookieName must be configured and contain no more than 128 characters.")
    .ValidateOnStart();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.Path = "/";
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
builder.Services.AddScoped<IOrderEmailService, OrderEmailService>();


var databaseProvider = builder.Configuration["DatabaseProvider"]?.Trim()
    ?? throw new InvalidOperationException("DatabaseProvider is required.");
switch (databaseProvider.ToUpperInvariant())
{
    case "SQLITE":
        var sqliteConnection = builder.Configuration.GetConnectionString("SQLite")
            ?? throw new InvalidOperationException("ConnectionStrings:SQLite is required when DatabaseProvider is SQLite.");
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(sqliteConnection));
        break;
    case "POSTGRESQL":
        var postgresConnection = builder.Configuration.GetConnectionString("PostgreSQL");
        if (string.IsNullOrWhiteSpace(postgresConnection))
            throw new InvalidOperationException("ConnectionStrings:PostgreSQL is required when DatabaseProvider is PostgreSQL.");
        builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(postgresConnection));
        break;
    default:
        throw new InvalidOperationException(
            $"Unsupported DatabaseProvider '{databaseProvider}'. Use 'SQLite' or 'PostgreSQL'.");
}

var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
    throw new InvalidOperationException("Jwt:Secret must be configured with at least 32 bytes using User Secrets or an environment variable.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];
var jwtExpirationMinutes = builder.Configuration.GetValue<int?>("Jwt:ExpirationMinutes");
var jwtCookieName = builder.Configuration[$"{AuthCookieOptions.SectionName}:CookieName"];
if (string.IsNullOrWhiteSpace(jwtIssuer) ||
    string.IsNullOrWhiteSpace(jwtAudience) ||
    jwtExpirationMinutes is null or <= 0 ||
    string.IsNullOrWhiteSpace(jwtCookieName))
{
    throw new InvalidOperationException(
        "Jwt:Issuer, Jwt:Audience, Jwt:CookieName, and a positive Jwt:ExpirationMinutes must be configured.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var authorizationHeader = context.Request.Headers.Authorization.ToString();
                if (authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    context.Token = authorizationHeader["Bearer ".Length..].Trim();
                }
                else if (context.Request.Cookies.TryGetValue(jwtCookieName, out var cookieToken))
                {
                    context.Token = cookieToken;
                }

                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IAdminOrderService, AdminOrderService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<ICustomerAccountService, CustomerAccountService>();
builder.Services.AddScoped<ICatalogQueryService, CatalogQueryService>();
builder.Services.AddScoped<ICatalogManagementService, CatalogManagementService>();
builder.Services.AddScoped<IShippingQuoteService, ShippingQuoteService>();
builder.Services.AddScoped<IShippingZoneManagementService, ShippingZoneManagementService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IPaymentLogSearchService, PaymentLogSearchService>();
builder.Services.AddScoped<IPaymentMethodManagementService, PaymentMethodManagementService>();
builder.Services.AddScoped<IPaymentProcessingService, PaymentProcessingService>();
builder.Services.AddHttpClient();
builder.Services.AddScoped<IPaymentNotificationVerifier, PaymentNotificationVerifier>();
builder.Services.AddHostedService<OrderReservationCleanupService>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference("/scalar/v1");
}

app.UseAuthentication();
app.UseMiddleware<CookieAntiforgeryMiddleware>();
app.UseAuthorization();
app.MapControllers();

await DbInitializer.InitializeAsync(app.Services);

app.Run();

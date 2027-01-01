using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Api.Hubs;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Infrastructure;
using PradeepSweetShop.Infrastructure.Data;
using PradeepSweetShop.Infrastructure.Security;
using PradeepSweetShop.Infrastructure.Storage;
using PradeepSweetShop.Infrastructure.Verification;

var builder = WebApplication.CreateBuilder(args);

// ============================================================================
// 0. DAILY ROLLING FILE LOGGING (LOGS/API-YYYY-MM-DD.LOG)
// ============================================================================
// Persists application logs (Information+) and framework warnings/errors to
// `PradeepSweetShop.Api/Logs/` (git-ignored), keeping 30 days of history.
var logDirectory = builder.Configuration["Logging:File:Directory"];
if (string.IsNullOrWhiteSpace(logDirectory))
{
    logDirectory = Path.Combine(builder.Environment.ContentRootPath, "Logs");
}
builder.Logging.AddProvider(new FileLoggerProvider(logDirectory));

// ============================================================================
// 1. JWT SIGNING SECRET (ADMIN AUTHENTICATION & ORDER TRACKING TOKENS)
// ============================================================================
// In Development, a random 64-byte secret is generated once and persisted inside
// the git-ignored `.local/jwt-key` file so tokens survive restarts.
// In Production, `JwtSettings__Secret` must be supplied via environment/secrets.
var secret = builder.Configuration["JwtSettings:Secret"];
if (string.IsNullOrWhiteSpace(secret) && builder.Environment.IsDevelopment())
{
    var directory = Path.Combine(builder.Environment.ContentRootPath, ".local");
    Directory.CreateDirectory(directory);

    var path = Path.Combine(directory, "jwt-key");
    if (!File.Exists(path))
    {
        File.WriteAllText(path, Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));
    }

    secret = File.ReadAllText(path).Trim();
    builder.Configuration["JwtSettings:Secret"] = secret;
}

// Fail fast if the JWT secret is missing, weak (< 64 bytes), or uses an old placeholder.
if (string.IsNullOrWhiteSpace(secret) ||
    Encoding.UTF8.GetByteCount(secret) < 64 ||
    secret.Contains("SuperSecretKeyForPradeep", StringComparison.Ordinal))
{
    throw new InvalidOperationException("Set JwtSettings__Secret to a new random secret of at least 64 bytes.");
}

// ============================================================================
// 2. DATABASE CONTEXT & CLEAN ARCHITECTURE LAYER REGISTRATION
// ============================================================================
// Registers SQL Server EF Core DbContext, Infrastructure repositories/security
// adapters, and Application use-case services.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddShopInfrastructure();
builder.Services.AddShopApplication();

// ============================================================================
// 3. CUSTOMER OTP VERIFICATION KEY & DELIVERY PROVIDERS (SMS / WHATSAPP / 2FACTOR / SMTP)
// ============================================================================
// Uses a separate random 64-byte HMAC key (independent of the JWT secret) to
// hash/verify customer OTP challenges without storing plaintext codes in SQL.
var verificationKey = builder.Configuration["CustomerAuth:VerificationKey"];
if (string.IsNullOrWhiteSpace(verificationKey) && builder.Environment.IsDevelopment())
{
    var directory = Path.Combine(builder.Environment.ContentRootPath, ".local");
    Directory.CreateDirectory(directory);

    var path = Path.Combine(directory, "customer-otp-key");
    if (!File.Exists(path))
    {
        File.WriteAllText(path, Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));
    }

    verificationKey = File.ReadAllText(path).Trim();
    builder.Configuration["CustomerAuth:VerificationKey"] = verificationKey;
}

if (string.IsNullOrWhiteSpace(verificationKey) || Encoding.UTF8.GetByteCount(verificationKey) < 64)
{
    throw new InvalidOperationException("Configure CustomerAuth__VerificationKey with an independent random secret of at least 64 bytes.");
}

// Prevent accidental deployment with the local file-based OTP pickup adapter.
if (!builder.Environment.IsDevelopment() && builder.Configuration["CustomerAuth:DeliveryMode"] != "Providers")
{
    throw new InvalidOperationException("Configure SMS and email verification providers for production.");
}

builder.Services.AddSingleton<CustomerSecurity>();
builder.Services.AddVerificationDelivery(builder.Configuration, builder.Environment);
builder.Services.AddProductImageStorage(builder.Configuration, builder.Environment, builder.Environment.WebRootPath);

// ============================================================================
// 4. ANTIFORGERY (CSRF PROTECTION) & DATA PROTECTION KEYS
// ============================================================================
// Customer cookie-based mutations require an `X-CSRF-TOKEN` header matching an
// HttpOnly SameSite=Strict cookie. Production enforces HTTPS `__Host-` cookies.
var secureCustomerCookies = !builder.Environment.IsDevelopment() ||
    !builder.Configuration.GetValue<bool>("CustomerAuth:AllowInsecureDevelopmentCookies");

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = secureCustomerCookies ? "__Host-psh-csrf" : "psh-csrf-dev";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = secureCustomerCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
    options.Cookie.Path = "/";
});

// Persist antiforgery Data Protection keys locally in Development so CSRF
// tokens remain valid across API restarts.
if (builder.Environment.IsDevelopment())
{
    var keyDirectory = new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, ".local", "data-protection"));
    builder.Services.AddDataProtection().PersistKeysToFileSystem(keyDirectory);
}

// ============================================================================
// 5. SHOP DELIVERY & PRICING CONFIGURATION VALIDATION
// ============================================================================
// Reads static shop rules (delivery pincodes, minimum order, fees, hours) from
// appsettings and fails fast on startup if any rule is invalid.
var shop = builder.Configuration.GetSection("Shop").Get<ShopOptions>() ?? new ShopOptions();
if (shop.MinimumOrder < 0 ||
    shop.DeliveryFee < 0 ||
    shop.FreeDeliveryFrom < 0 ||
    shop.MinimumOrder > 1_000_000 ||
    shop.DeliveryFee > 1_000_000 ||
    shop.EstimatedDeliveryMinutes <= 0 ||
    shop.DeliveryPincodes.Length == 0 ||
    shop.DeliveryPincodes.Any(pin => !Regex.IsMatch(pin, @"^[0-9]{6}$")))
{
    throw new InvalidOperationException("Configure valid shop delivery rules before starting the API.");
}

builder.Services.AddSingleton(shop);

// ============================================================================
// 6. CORS POLICY (FRONTEND ORIGIN ACCESS)
// ============================================================================
// Allows credentials (cookies/headers) only from explicitly configured origins
// and exposes pagination (`X-Total-Count`) and throttling (`Retry-After`) headers.
builder.Services.AddCors(options =>
    options.AddPolicy("CorsPolicy", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (origins.Length > 0)
        {
            policy.WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
                .WithExposedHeaders("X-Total-Count", "Retry-After");
        }
    }));

// ============================================================================
// 7. AUTHENTICATION (DUAL SCHEME: ADMIN JWT BEARER + CUSTOMER SESSION COOKIE)
// ============================================================================
// Uses a policy scheme ("Shop") to inspect each incoming request:
//   - Requests with `Authorization: Bearer ...` or SignalR `?access_token=` -> Admin JWT
//   - All other requests -> Customer cookie session handler
builder.Services.AddAuthentication("Shop")
    .AddPolicyScheme("Shop", "Shop authentication", options =>
    {
        options.ForwardDefaultSelector = context =>
            context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
            (context.Request.Path.StartsWithSegments("/hubs/orders") && context.Request.Query.ContainsKey("access_token"))
                ? JwtBearerDefaults.AuthenticationScheme
                : CustomerSecurity.Scheme;
    })
    .AddScheme<AuthenticationSchemeOptions, CustomerSessionHandler>(CustomerSecurity.Scheme, _ => { })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            // SignalR WebSockets cannot send Authorization headers from browsers,
            // so extract the admin JWT from the `access_token` query string on `/hubs/orders`.
            OnMessageReceived = context =>
            {
                if (context.Request.Path.StartsWithSegments("/hubs/orders"))
                {
                    context.Token = context.Request.Query["access_token"];
                }

                return Task.CompletedTask;
            },

            // Verify on every admin request that the admin account still exists
            // and the token's `password_version` matches the current password hash
            // (so changing the password revokes all existing JWTs immediately).
            OnTokenValidated = async context =>
            {
                if (!int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
                {
                    context.Fail("Invalid session.");
                    return;
                }

                var admins = context.HttpContext.RequestServices.GetRequiredService<IAdminAuthService>();
                var isAdmin = context.Principal?.FindFirstValue(ClaimTypes.Role) == "Admin";
                var passwordVersion = context.Principal?.FindFirstValue("password_version");

                if (!isAdmin || !await admins.ValidateSession(id, passwordVersion))
                {
                    context.Fail("The session has expired. Sign in again.");
                }
            }
        };
    });

builder.Services.AddAuthorization();

// ============================================================================
// 8. WEB API, SIGNALR, OPENAPI & GLOBAL EXCEPTION HANDLING
// ============================================================================
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// ============================================================================
// 9. PER-IP RATE LIMITING (BRUTE-FORCE & ABUSE PROTECTION)
// ============================================================================
// Applies fixed 1-minute sliding windows per client IP for sensitive endpoints
// (admin login, checkout, reviews, tracking, SignalR hub, and OTP send/verify).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString();
        }

        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Too many requests. Please wait a minute and try again." },
            cancellationToken);
    };

    var policies = new (string Name, int DefaultLimit)[]
    {
        ("login", 5),
        ("orders", 10),
        ("reviews", 5),
        ("tracking", 30),
        ("hub", 60),
        ("customer-send", 10),
        ("customer-verify", 30)
    };

    foreach (var (name, limit) in policies)
    {
        options.AddPolicy(name, httpContext => RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue<int?>("RateLimits:" + name) ?? limit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    }
});

// ============================================================================
// 10. HTTP REQUEST PIPELINE & MIDDLEWARE ORDER
// ============================================================================
var app = builder.Build();

// Convert unhandled exceptions and SQL concurrency conflicts into clean JSON responses.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    // Expose OpenAPI specification only in Development.
    app.MapOpenApi();
}
else
{
    // Enforce HTTPS and HSTS in Production.
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Add defensive security headers to every API response.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.CacheControl = "no-store";
    await next();
});

app.UseStaticFiles();
app.UseCors("CorsPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Map REST API controllers and real-time SignalR order hub.
app.MapControllers();
app.MapHub<OrderHub>("/hubs/orders").RequireRateLimiting("hub");

// ============================================================================
// 11. STARTUP DATABASE INITIALIZATION & PRODUCTION SAFETY CHECKS
// ============================================================================
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    if (app.Environment.IsDevelopment())
    {
        // Development automatically creates the database, applies idempotent SQL
        // upgrade scripts, and seeds initial demo catalog/orders if empty.
        context.Database.EnsureCreated();

        var upgradeScripts = new[]
        {
            "upgrade-orders.sql",
            "upgrade-customers.sql",
            "upgrade-shop-status.sql",
            "upgrade-product-images.sql"
        };

        foreach (var script in upgradeScripts)
        {
            using var resource = typeof(ApplicationDbContext).Assembly
                .GetManifestResourceStream("PradeepSweetShop.Infrastructure.Data." + script)!;
            using var reader = new StreamReader(resource);
            context.Database.ExecuteSqlRaw(reader.ReadToEnd());
        }

        DbInitializer.Initialize(context, builder.Configuration);
    }
    else
    {
        // Production never runs automatic schema creation or demo seeding.
        // Verify connectivity and refuse to boot if any known dev admin password remains.
        if (!await context.Database.CanConnectAsync())
        {
            throw new InvalidOperationException("Database is unavailable.");
        }

        foreach (var user in await context.AdminUsers.ToListAsync())
        {
            if (PasswordHasher.VerifyPassword("admin123", user.PasswordHash, user.Salt) ||
                PasswordHasher.VerifyPassword("adminpassword123", user.PasswordHash, user.Salt))
            {
                throw new InvalidOperationException("Replace the development admin password before production deployment.");
            }
        }
    }
}

app.Run();

using Asp.Versioning;
using HarishERP.Api.Authorization;
using HarishERP.Api.Controllers;
using HarishERP.Api.Exceptions;
using HarishERP.Api.Health;
using HarishERP.Api.Middleware;
using HarishERP.Api.Services;
using HarishERP.Infrastructure;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Seed;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using Serilog;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddWindowsService();
var forwardedHeaders = builder.Configuration.GetSection("ForwardedHeaders");
var knownProxies = forwardedHeaders.GetSection("KnownProxies").Get<string[]>() ?? [];
var knownNetworks = forwardedHeaders.GetSection("KnownNetworks").Get<string[]>() ?? [];
var forwardedLimit = forwardedHeaders.GetValue<int?>("ForwardLimit");
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Loopback proxies work by default; add remote proxies/networks explicitly for other hosts or containers.
    if (forwardedLimit is { } limit)
        options.ForwardLimit = limit > 0 ? limit : throw new InvalidOperationException("ForwardedHeaders:ForwardLimit must be at least 1.");
    foreach (var raw in knownProxies)
    {
        if (!System.Net.IPAddress.TryParse(raw?.Trim(), out var proxy))
            throw new InvalidOperationException($"ForwardedHeaders:KnownProxies contains an invalid IP address: '{raw}'.");
        options.KnownProxies.Add(proxy);
    }
    foreach (var raw in knownNetworks)
    {
        if (!System.Net.IPNetwork.TryParse(raw?.Trim(), out var network))
            throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks contains an invalid CIDR network: '{raw}'.");
        options.KnownIPNetworks.Add(network);
    }
});

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    // CERT-In expects 180 days of logs; keep the file sink bounded instead of unbounded growth.
    .WriteTo.File(Path.Combine(builder.Environment.ContentRootPath, "logs", "harisherp-.log"),
        rollingInterval: RollingInterval.Day, retainedFileCountLimit: 180, shared: true)
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddApiVersioning(options =>
{
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.ReportApiVersions = true;
}).AddMvc();
builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        try
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var tenantKey = context.HttpContext.User.FindFirst("tenant_id")?.Value
                ?? context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Tenancy:Key"];
            db.AuditLogs.Add(new AuditLog
            {
                TenantKey = string.IsNullOrWhiteSpace(tenantKey) ? null : tenantKey,
                Action = "auth.rate_limited",
                Resource = (context.HttpContext.GetEndpoint() as Microsoft.AspNetCore.Routing.RouteEndpoint)?.RoutePattern.RawText ?? "auth",
                StatusCode = StatusCodes.Status429TooManyRequests
            });
            await db.SaveChangesAsync(token);
        }
        catch
        {
            // Never leak request data or fail the 429 response because auditing failed.
            Log.Warning("Tenant rate-limit audit write failed");
        }
    };
    options.AddPolicy("auth", context =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Security:AuthRateLimitPerMinute", 10),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddSignalR();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<IEntityChangeSink, SignalrEntityChangeSink>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<RecurringController>();
builder.Services.AddHostedService<RecurringAutoFireService>();
builder.Services.AddHostedService<NotificationScheduler>();
builder.Services.AddHostedService<AuditRetentionService>();
builder.Services.AddHostedService<SfaSyncMonitorService>();

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.StartsWith("REPLACE_", StringComparison.Ordinal))
    throw new InvalidOperationException("Jwt:Key must be set from configuration/environment (Jwt__Key).");
if (builder.Environment.IsProduction() && jwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters in production.");
if (builder.Configuration.GetValue("Tenancy:SharedDatabase", false))
    throw new InvalidOperationException("Tenancy:SharedDatabase is not supported. Run one tenant per HarishERP instance and database (see README).");
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
if (string.IsNullOrWhiteSpace(jwtIssuer))
    throw new InvalidOperationException("Jwt:Issuer must be configured.");
var jwtAudience = builder.Configuration["Jwt:Audience"];
if (string.IsNullOrWhiteSpace(jwtAudience))
    throw new InvalidOperationException("Jwt:Audience must be configured.");
var authIssuerValue = builder.Configuration["AuthServer:Issuer"];
if (string.IsNullOrWhiteSpace(authIssuerValue))
    throw new InvalidOperationException("AuthServer:Issuer must be configured (AuthServer__Issuer).");
var authIssuer = authIssuerValue.TrimEnd('/') + "/";
var jwksUrlValue = builder.Configuration["AuthServer:JwksUrl"];
string jwksUri;
if (string.IsNullOrWhiteSpace(jwksUrlValue))
    jwksUri = $"{authIssuer}.well-known/jwks";
else if (Uri.TryCreate(jwksUrlValue, UriKind.Absolute, out var jwksUrl))
    jwksUri = jwksUrl.ToString();
else
    throw new InvalidOperationException("AuthServer:JwksUrl must be an absolute URL (AuthServer__JwksUrl).");
var authAudience = builder.Configuration["AuthServer:Audience"];
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var issuer = jwtIssuer;
        var audience = jwtAudience;
        Microsoft.IdentityModel.Tokens.JsonWebKeySet? cachedJwks = null;
        DateTime jwksAt = DateTime.MinValue;
        object jwksLock = new();
        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuers = new[] { issuer, authIssuer, authIssuer.TrimEnd('/') }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            ValidAudiences = new[] { audience, authAudience }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            IssuerSigningKeyResolver = (token, securityToken, kid, parameters) =>
            {
                var keys = new List<Microsoft.IdentityModel.Tokens.SecurityKey>
                {
                    new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwtKey))
                };
                try
                {
                    Microsoft.IdentityModel.Tokens.JsonWebKeySet? jwks;
                    lock (jwksLock)
                    {
                        if (cachedJwks is null || DateTime.UtcNow - jwksAt > TimeSpan.FromMinutes(5))
                        {
                            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                            var json = http.GetStringAsync(jwksUri).GetAwaiter().GetResult();
                            cachedJwks = new Microsoft.IdentityModel.Tokens.JsonWebKeySet(json);
                            jwksAt = DateTime.UtcNow;
                        }
                        jwks = cachedJwks;
                    }
                    if (jwks is not null) keys.AddRange(jwks.GetSigningKeys());
                }
                catch { /* AuthServer JWKS unavailable; legacy symmetric tokens still validate. */ }
                return keys;
            }
        };
        options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // Browser sessions authenticate API and SignalR calls with the HttpOnly access cookie.
                if (string.IsNullOrEmpty(context.Request.Headers.Authorization) &&
                    string.IsNullOrEmpty(context.Token))
                {
                    var token = context.Request.Cookies["harish_at"];
                    if (!string.IsNullOrEmpty(token)) context.Token = token;
                }
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Permissions.All)
        options.AddPolicy(permission, policy => policy.RequireClaim("permission", permission));
    // Deny-by-default: endpoints that must be public opt in with [AllowAnonymous].
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddSingleton<IAuthorizationPolicyProvider, ModulePolicyProvider>();
builder.Services.AddScoped<ILiveEntitlementService, LiveEntitlementService>();
builder.Services.AddScoped<IPlatformSupportGrantValidator, PlatformSupportGrantValidator>();
builder.Services.AddScoped<IEffectiveConfigurationService, EffectiveConfigurationService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IConfigurationResolver, ConfigurationResolver>();
builder.Services.AddScoped<IErpPolicyService, ErpPolicyService>();
builder.Services.AddScoped<IAuthorizationHandler, ModuleHandler>();
builder.Services.Configure<Microsoft.AspNetCore.Authentication.AuthenticationOptions>(o =>
{
    o.DefaultAuthenticateScheme = Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;
    o.DefaultChallengeScheme = Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;
});

var apiCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (apiCorsOrigins.Length > 0)
            policy.WithOrigins(apiCorsOrigins).AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
    headers["Content-Security-Policy"] =
        "default-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'; object-src 'none'; " +
        "script-src 'self' https://accounts.google.com; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob: https://*.googleusercontent.com; " +
        "font-src 'self' data:; " +
        "connect-src 'self' https://accounts.google.com https://www.googleapis.com ws: wss:; " +
        "worker-src 'self' blob:; frame-src https://accounts.google.com";
    if (!app.Environment.IsDevelopment())
        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    await next();
});
app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    var skip = method is not ("POST" or "PUT" or "PATCH" or "DELETE")
        || context.Request.Path.StartsWithSegments("/api/auth")
        || context.Request.Path.StartsWithSegments("/hubs");
    if (skip)
    {
        await next();
        return;
    }

    var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    var userName = context.User.Identity?.Name;
    var role = context.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var tenantKey = context.User.FindFirst("tenant_id")?.Value
        ?? context.RequestServices.GetRequiredService<IConfiguration>()["Tenancy:Key"];
    var statusCode = StatusCodes.Status500InternalServerError;
    try
    {
        await next();
        statusCode = context.Response.StatusCode;
    }
    catch
    {
        statusCode = StatusCodes.Status500InternalServerError;
        throw;
    }
    finally
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditLogs.Add(new AuditLog
            {
                TenantKey = string.IsNullOrWhiteSpace(tenantKey) ? null : tenantKey,
                UserId = userId,
                UserName = userName,
                Role = string.IsNullOrWhiteSpace(role) ? null : role,
                Action = $"mutation.{method}",
                Resource = (context.GetEndpoint() as Microsoft.AspNetCore.Routing.RouteEndpoint)?.RoutePattern.RawText ?? "unmatched",
                StatusCode = statusCode
            });
            await db.SaveChangesAsync();
        }
        catch
        {
            // Audit must never fail the request or leak request data into logs.
            Log.Warning("Tenant mutation audit write failed");
        }
    }
});
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();
app.MapHealthChecks("/api/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString() })
        });
    }
}).AllowAnonymous();
app.MapHub<HarishERP.Api.Hubs.ErpHub>("/hubs/erp");

// DB-first option: set Database:AutoMigrate=false and apply database/migrations/tenant.sql instead.
// SaaS (multi-tenant) mode has no single database to migrate at startup: each tenant DB is
// created and migrated by the platform provisioner before the first login.
var saasMode = !string.IsNullOrWhiteSpace(app.Configuration["Tenancy:DatabaseTemplate"])
               && string.IsNullOrWhiteSpace(app.Configuration["Tenancy:Key"]);
if (app.Environment.IsProduction())
{
    if (saasMode && string.IsNullOrWhiteSpace(app.Configuration["Platform:ApiKey"]))
        throw new InvalidOperationException("Platform:ApiKey must be set in production SaaS mode.");
    if (!saasMode && string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Default")))
        throw new InvalidOperationException("ConnectionStrings:Default must be configured in production single-tenant mode.");
    var corsOrigins = app.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
    if (corsOrigins.Length == 0)
        throw new InvalidOperationException("Cors:AllowedOrigins must be configured in production.");
}
if (!saasMode && app.Configuration.GetValue("Database:AutoMigrate", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational()) await db.Database.MigrateAsync();
}

// Seed global reference data + platform defaults. A dedicated DbContext with no tenant
// context is used so the seeded rows stay global even when Tenancy:Key is configured.
if (!saasMode)
{
    try
    {
        using var scope = app.Services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();
        await using var seedDb = new AppDbContext(options);
        if (seedDb.Database.IsRelational())
            await FoundationSeeder.SeedAsync(seedDb);
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Reference data seeding failed; the API will start but reference lookups may be empty");
    }
}

app.Run();

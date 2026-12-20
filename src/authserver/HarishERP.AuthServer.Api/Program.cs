using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Services;
using HarishERP.AuthServer.Authorization;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddWindowsService();
var config = builder.Configuration;

var forwardedHeaders = config.GetSection("ForwardedHeaders");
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

var authConnection = config.GetConnectionString("AuthConnection");
if (string.IsNullOrWhiteSpace(authConnection))
    throw new InvalidOperationException("ConnectionStrings:AuthConnection must be set (e.g. ConnectionStrings__AuthConnection).");

builder.Services.AddDbContext<AuthDbContext>(options =>
{
    options.UseSqlServer(authConnection);
    options.UseOpenIddict();
});

// Kestrel configuration for OpenIddict
builder.Services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(options =>
{
    options.AllowSynchronousIO = true;
});
// IIS server options not needed for Kestrel-only deployment

builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.User.RequireUniqueEmail = false;
})
.AddEntityFrameworkStores<AuthDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    // Keep MVC admin login UX while also satisfying OpenIddict interactive challenge.
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.AccessDeniedPath = "/login";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/connect/authorize"))
        {
            var returnUrl = Uri.EscapeDataString(ctx.Request.Path + ctx.Request.QueryString);
            ctx.Response.Redirect("/Admin/Account/Login?returnUrl=" + returnUrl);
        }
        else
            ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// Usernames are unique per tenant, not per auth database (see TenantAwareUserValidator).
builder.Services.RemoveAll<IUserValidator<AppUser>>();
builder.Services.AddScoped<IUserValidator<AppUser>, TenantAwareUserValidator>();

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IEmailSender, EmailSender>();
builder.Services.AddScoped<ISMSSender, SmsSender>();
builder.Services.AddScoped<IWhatsAppSender, WhatsAppSender>();
var jwtSection = config.GetSection("Jwt");
var configuredJwtKey = jwtSection["Key"];
if (string.IsNullOrWhiteSpace(configuredJwtKey) ||
    configuredJwtKey.StartsWith("REPLACE_", StringComparison.Ordinal) ||
    configuredJwtKey.Contains("change-me", StringComparison.OrdinalIgnoreCase) && builder.Environment.IsProduction())
    throw new InvalidOperationException("Jwt:Key must be set from configuration/environment (Jwt__Key).");
if (builder.Environment.IsProduction() && configuredJwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters in production.");
if (config.GetValue("Tenancy:SharedDatabase", false))
    throw new InvalidOperationException("Tenancy:SharedDatabase is not supported. Run one tenant per HarishERP.AuthServer instance and database (see deployment/authserver/README.md).");
var jwtKey = Encoding.UTF8.GetBytes(configuredJwtKey);
var jwtIssuer = jwtSection["Issuer"];
var jwtAudience = jwtSection["Audience"];
if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
    throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be configured.");
var spaClientId = config["OpenIddict:SpaClientId"];
var apiScope = config["OpenIddict:ApiScope"];
if (string.IsNullOrWhiteSpace(spaClientId) || string.IsNullOrWhiteSpace(apiScope))
    throw new InvalidOperationException("OpenIddict:SpaClientId and OpenIddict:ApiScope must be configured.");

builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseEntityFrameworkCore()
            .UseDbContext<AuthDbContext>();
    })
    .AddServer(options =>
    {
        var issuer = config["OpenIddict:Issuer"];
        if (!string.IsNullOrWhiteSpace(issuer))
            options.SetIssuer(new Uri(issuer));
        options.SetAuthorizationEndpointUris("/connect/authorize");
        options.SetTokenEndpointUris("/connect/token");
        options.SetConfigurationEndpointUris("/.well-known/openid-configuration");
        options.SetCryptographyEndpointUris("/.well-known/jwks");
        options.SetIntrospectionEndpointUris("/connect/introspect");
        options.SetUserinfoEndpointUris("/connect/userinfo");
        options.SetLogoutEndpointUris("/connect/logout"); // OpenIddict 5 endpoint name

        options.AllowAuthorizationCodeFlow()
            .RequireProofKeyForCodeExchange();
        options.AllowPasswordFlow();
        options.AllowClientCredentialsFlow();
        options.AllowRefreshTokenFlow();

        options.RegisterScopes("openid", "profile", "email", "roles", "offline_access", apiScope);

        // Production: configure persisted certs via OpenIddict:SigningCertPath/Password and OpenIddict:EncryptionCertPath/Password.
        var signingCertPath = config["OpenIddict:SigningCertPath"];
        var encCertPath = config["OpenIddict:EncryptionCertPath"];
        if (!string.IsNullOrWhiteSpace(signingCertPath))
            options.AddSigningCertificate(System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12FromFile(signingCertPath!, config["OpenIddict:SigningCertPassword"]));
        else if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Test"))
            options.AddDevelopmentSigningCertificate();
        else
            throw new InvalidOperationException("OpenIddict:SigningCertPath must be configured in production.");

        if (!string.IsNullOrWhiteSpace(encCertPath))
            options.AddEncryptionCertificate(System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12FromFile(encCertPath!, config["OpenIddict:EncryptionCertPassword"]));
        else if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Test"))
            options.AddDevelopmentEncryptionCertificate();
        else
            throw new InvalidOperationException("OpenIddict:EncryptionCertPath must be configured in production.");

        // Keep access tokens unencrypted for existing JWT bearer APIs.
        options.DisableAccessTokenEncryption();

        var aspNetCore = options.UseAspNetCore()
            .EnableAuthorizationEndpointPassthrough()
            .EnableTokenEndpointPassthrough()
            .EnableUserinfoEndpointPassthrough()
            .EnableLogoutEndpointPassthrough()
            .EnableStatusCodePagesIntegration();
        if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Test"))
            aspNetCore.DisableTransportSecurityRequirement(); // local http:// dev and integration tests only

        // Browser SPA tokens never reach JavaScript: move them into HttpOnly cookies
        // before the token response is serialized, and expose only display claims.
        options.AddEventHandler<OpenIddictServerEvents.ApplyTokenResponseContext>(builder =>
        {
            // Must run before OpenIddict's ASP.NET Core JSON writer (order 100_000).
            builder.SetOrder(50_000);
            builder.UseInlineHandler(context =>
            {
                if (context.Request?.ClientId != spaClientId ||
                    context.Response is null ||
                    string.IsNullOrEmpty(context.Response.AccessToken))
                    return default;

                var httpRequest = context.Transaction.GetHttpRequest();
                if (httpRequest is null) return default;

                AuthCookies.SetSsoSession(httpRequest.HttpContext.Response, httpRequest.IsHttps, context.Response.AccessToken);
                context.Response.AccessToken = null;
                context.Response.RefreshToken = null;
                context.Response.IdToken = null;
                return default;
            });
        });
    })
    .AddValidation(options =>
    {
        options.UseLocalServer();
        options.UseAspNetCore();
    });

// MVC + API support
builder.Services.AddControllersWithViews()
    .AddApplicationPart(typeof(Program).Assembly);
builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "HarishERP.AuthServer API",
        Version = "v1",
        Description = "Central auth service — Identity, JWT, TOTP 2FA, External Login (Google/GitHub)"
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using the Bearer scheme."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var corsOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
var angularAppUrl = config["AngularAppUrl"];
if (string.IsNullOrWhiteSpace(angularAppUrl) || angularAppUrl.StartsWith("REPLACE_", StringComparison.Ordinal))
    throw new InvalidOperationException("AngularAppUrl must be configured.");
var googleSection = config.GetSection("ExternalAuth:Google");

if (builder.Environment.IsProduction() && corsOrigins.Length == 0)
    throw new InvalidOperationException("Cors:AllowedOrigins must be configured in production.");
builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularApp", policy =>
    {
        if (corsOrigins.Length > 0)
            policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod();
    });
});


// In-process auth rate limiting on login/setup/refresh (per IP, default 10/min).
// Production should also rate-limit at the reverse proxy in front of /auth-api and /connect/*.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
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

// Dual authentication: JWT for API + Cookies for MVC Admin Panel
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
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
        IssuerSigningKey = new SymmetricSecurityKey(jwtKey),
        NameClaimType = "name",
        RoleClaimType = ClaimTypes.Role,
        ClockSkew = TimeSpan.FromMinutes(1)
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (string.IsNullOrEmpty(context.Request.Headers.Authorization) &&
                string.IsNullOrEmpty(context.Token))
            {
                var token = context.Request.Cookies[AuthCookies.AccessToken];
                if (!string.IsNullOrEmpty(token)) context.Token = token;
            }
            return Task.CompletedTask;
        }
    };
})
.AddCookie("AdminCookie", options =>
{
    options.LoginPath = "/Admin/Account/Login";
    options.LogoutPath = "/Admin/Account/Logout";
    options.AccessDeniedPath = "/Admin/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.Name = "HarishERP.Admin";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
// Conditionally register Google OAuth
var googleClientId = googleSection["ClientId"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !googleClientId.StartsWith("REPLACE_", StringComparison.Ordinal))
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleSection["ClientSecret"] ?? "";
        options.CallbackPath = "/api/auth/external-login/callback";
        options.SaveTokens = true;
        options.Events.OnRemoteFailure = context =>
        {
            context.Response.Redirect($"{angularAppUrl}/login?error=external_login_failed&provider=Google");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    });
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin", "SuperAdmin"));
    options.AddPolicy("AdminCookie", policy =>
    {
        policy.AddAuthenticationSchemes("AdminCookie");
        policy.RequireAuthenticatedUser();
    });
});

var app = builder.Build();
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.Use(async (ctx, next) =>
    {
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["X-Frame-Options"] = "DENY";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
        // Admin views load Bootstrap and Bootstrap Icons from jsDelivr.
        ctx.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; font-src 'self' data: https://cdn.jsdelivr.net";
        await next();
    });
}

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Test"))
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "HarishERP.AuthServer v1");
        c.RoutePrefix = "swagger";
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseCors("AngularApp");
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// MVC routes
app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "HarishERP.AuthServer" })).AllowAnonymous();

// Ensure schema + seed OpenIddict data (creates tables on a fresh DB).
using (var scope = app.Services.CreateScope())
{
    var seeder = new OpenIddictSeeder(scope.ServiceProvider);
    await seeder.SeedAsync(app.Configuration.GetValue("Database:AutoMigrate", true));
}

// Seed Identity roles (mirrors HarishERP permissions; keep AuthPermissions lists identical).
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var roleName in AuthPermissions.Roles)
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            await roleManager.CreateAsync(new IdentityRole(roleName));
        }
    }
}

// Single-tenant installs predate AppUser.TenantKey; adopt the configured key on first start.
var configuredTenant = app.Configuration["Tenancy:Key"];
if (!string.IsNullOrWhiteSpace(configuredTenant))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<HarishERP.AuthServer.Data.AuthDbContext>();
    if (db.Database.IsRelational())
    {
        var key = configuredTenant.Trim().ToLowerInvariant();
        await db.Users.Where(u => u.TenantKey == "").ExecuteUpdateAsync(s => s.SetProperty(u => u.TenantKey, key));
    }
}

app.Run();

public partial class Program { }

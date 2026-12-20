using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarishERP.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class AuthHardeningTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    public AuthHardeningTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private WebApplicationFactory<Program> NewApp(int? authLimit = null, string? tenantKey = null, string? environment = null)
    {
        var dbName = $"auth-hardening-{Guid.NewGuid():N}";
        return _factory.WithWebHostBuilder(b =>
        {
            if (environment is not null)
            {
                b.UseEnvironment(environment);
                b.UseSetting("Jwt:Key", "test-only-jwt-signing-key-32-chars-minimum!");
                b.UseSetting("AuthServer:Issuer", "http://localhost:5101");
            }
            var settings = new Dictionary<string, string?>();
            if (authLimit is { } limit)
                settings["Security:AuthRateLimitPerMinute"] = limit.ToString();
            // Tests must not inherit the developer's local tenant key from appsettings.Development.json.
            settings["Tenancy:Key"] = tenantKey ?? "";
            settings["Tenancy:DatabaseTemplate"] = "";
            b.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(settings));
            b.ConfigureServices(s =>
            {
                var type = typeof(AppDbContext);
                var descriptors = s.Where(d =>
                    d.ServiceType == type ||
                    (d.ServiceType.IsGenericType &&
                     (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                      d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                     d.ServiceType.GetGenericArguments().Contains(type))).ToList();
                foreach (var d in descriptors) s.Remove(d);
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
            });
        });
    }

    private static async Task<bool> HasAuditAsync(WebApplicationFactory<Program> app, string action)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLogs.AnyAsync(a => a.Action == action);
    }

    private static async Task<(string access, string refresh)> SetupTokensAsync(HttpClient client, string username)
    {
        var res = await client.PostAsJsonAsync("/api/auth/setup",
            new { username, password = "password123", email = username + "@b.com", name = "Owner" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    private static async Task<string> SetupAsync(HttpClient client, string username) =>
        (await SetupTokensAsync(client, username)).refresh;

    [Fact]
    public async Task RefreshToken_IsStoredHashed_AndRotatesWithinFamily()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var refresh = await SetupAsync(client, "owner_hash");

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = db.RefreshTokens.Single();
            Assert.Equal(string.Empty, stored.Token);
            Assert.Equal(Hash(refresh), stored.TokenHash);
            Assert.DoesNotContain(refresh, stored.TokenHash);
            Assert.NotNull(stored.FamilyId);
        }

        var rotated = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var next = (await rotated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString()!;
        Assert.NotEqual(refresh, next);

        using var check = app.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var old = checkDb.RefreshTokens.Single(t => t.TokenHash == Hash(refresh));
        var fresh = checkDb.RefreshTokens.Single(t => t.TokenHash == Hash(next));
        Assert.True(old.Revoked);
        Assert.False(fresh.Revoked);
        Assert.Equal(old.FamilyId, fresh.FamilyId);
        Assert.Contains(checkDb.AuditLogs, a => a.Action == "auth.refresh" && a.UserId == old.UserId);
    }

    [Fact]
    public async Task ReplayedRefreshToken_RevokesWholeFamily_AndIsAuditedWithoutTheToken()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var refresh = await SetupAsync(client, "owner_reuse");
        var first = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        var next = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString()!;

        var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(db.RefreshTokens.Single(t => t.TokenHash == Hash(next)).Revoked);
        var audit = db.AuditLogs.Single(a => a.Action == "auth.refresh.reuse");
        Assert.DoesNotContain(refresh, JsonSerializer.Serialize(audit));
    }

    [Fact]
    public async Task LegacyPlaintextRefreshToken_StillRotates()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var refresh = await SetupAsync(client, "owner_legacy");

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = db.RefreshTokens.Single();
            row.Token = refresh;
            row.TokenHash = string.Empty;
            row.FamilyId = null;
            await db.SaveChangesAsync();
        }

        var res = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task TenantSetup_IsUnavailable_OutsideDevelopment()
    {
        using var app = NewApp(environment: "Staging");
        var res = await app.CreateClient().PostAsJsonAsync("/api/auth/setup",
            new { username = "owner_prod", password = "password123", email = "owner_prod@b.com", name = "Owner" });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public void InvalidForwardedProxyConfig_FailsStartup()
    {
        using var app = NewApp().WithWebHostBuilder(b =>
            b.UseSetting("ForwardedHeaders:KnownProxies:0", "not-an-ip"));
        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("KnownProxies", ex.ToString());
    }

    [Fact]
    public void InvalidJwksUrl_FailsStartup()
    {
        using var app = NewApp(environment: "Staging").WithWebHostBuilder(b =>
            b.UseSetting("AuthServer:JwksUrl", "not-an-absolute-url"));
        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("JwksUrl", ex.ToString());
    }

    [Fact]
    public void SharedDatabaseTenancy_FailsStartup()
    {
        using var app = NewApp().WithWebHostBuilder(b =>
            b.UseSetting("Tenancy:SharedDatabase", "true"));
        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("SharedDatabase", ex.ToString());
    }

    [Fact]
    public async Task Refresh_WithMissingToken_IsRejected()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_IsRateLimitedAtTheConfiguredLimit()
    {
        using var app = NewApp(2);
        var client = app.CreateClient();
        var attempt = () => client.PostAsJsonAsync("/api/auth/login",
            new { username = "nobody", password = "wrongpassword" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await attempt()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await attempt()).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await attempt()).StatusCode);
        Assert.True(await HasAuditAsync(app, "auth.rate_limited"));
    }

    [Fact]
    public async Task FailedLogin_IsAuditedWithoutCredentials()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        await SetupAsync(client, "owner_failed_login_audit");

        var denied = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_failed_login_audit", password = "wrong-password-123" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == "auth.login.failed");
        Assert.Equal("owner_failed_login_audit", audit.UserName);
        Assert.Equal(401, audit.StatusCode);
        var serialized = JsonSerializer.Serialize(audit);
        Assert.DoesNotContain("wrong-password-123", serialized);
    }

    [Fact]
    public async Task Login_WithTotpEnabled_RequiresAValidCode()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var username = "owner_totp";
        await SetupAsync(client, username);
        var secret = TotpHelper.GenerateSecret();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = db.Users.Single();
            user.TotpSecret = secret;
            user.TotpEnabled = true;
            await db.SaveChangesAsync();
        }

        var challenge = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "password123" });
        Assert.Equal(HttpStatusCode.OK, challenge.StatusCode);
        var payload = await challenge.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(payload.GetProperty("twoFactorRequired").GetBoolean());
        Assert.False(payload.TryGetProperty("accessToken", out _));

        var correct = TotpHelper.CurrentCode(secret);
        var wrong = correct == "000000" ? "000001" : "000000";
        var bad = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "password123", code = wrong });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        Assert.True(await HasAuditAsync(app, "auth.login.failed"));

        var good = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "password123", code = correct });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        var tokens = await good.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(tokens.TryGetProperty("accessToken", out _));
        Assert.True(tokens.TryGetProperty("refreshToken", out _));
    }

    [Fact]
    public async Task ChangePassword_RevokesExistingRefreshTokens()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var (access, refresh) = await SetupTokensAsync(client, "owner_pwd_change");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        var changed = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "password123", newPassword = "newpassword456" });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.True(await HasAuditAsync(app, "auth.password.change"));
    }

    [Fact]
    public async Task LogoutAll_RevokesEveryRefreshToken_AndIsAudited()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var (access, refresh) = await SetupTokensAsync(client, "owner_logout_all");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        var res = await client.PostAsync("/api/auth/logout-all", null);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.True(await HasAuditAsync(app, "auth.logout-all"));
    }

    [Fact]
    public async Task EnablingTotp_RevokesExistingRefreshTokens()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var (access, refresh) = await SetupTokensAsync(client, "owner_totp_revoke");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        var setup = await client.PostAsJsonAsync("/api/auth/2fa/setup", new { });
        setup.EnsureSuccessStatusCode();
        var secret = (await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("secret").GetString()!;
        var enabled = await client.PostAsJsonAsync("/api/auth/2fa/verify", new { code = TotpHelper.CurrentCode(secret) });
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);

        var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.True(await HasAuditAsync(app, "auth.totp.setup"));
        Assert.True(await HasAuditAsync(app, "auth.totp.enable"));
    }

    [Fact]
    public async Task TotpSetup_WhenAlreadyEnabled_RevokesRefreshTokens()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var username = "owner_totp_reenroll";
        await SetupAsync(client, username);
        var secret = TotpHelper.GenerateSecret();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = db.Users.Single();
            user.TotpSecret = secret;
            user.TotpEnabled = true;
            await db.SaveChangesAsync();
        }

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username, password = "password123", code = TotpHelper.CurrentCode(secret) });
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        var access = tokens.GetProperty("accessToken").GetString()!;
        var refresh = tokens.GetProperty("refreshToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        // The login above consumed this time-step; reset it so this test exercises re-enrolment, not replay blocking.
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Single().TotpLastCounter = 0;
            await db.SaveChangesAsync();
        }

        var wrong = TotpHelper.CurrentCode(secret) == "000000" ? "000001" : "000000";
        var denied = await client.PostAsJsonAsync("/api/auth/2fa/setup", new { code = wrong });
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);

        var reenroll = await client.PostAsJsonAsync("/api/auth/2fa/setup", new { code = TotpHelper.CurrentCode(secret) });
        reenroll.EnsureSuccessStatusCode();
        var newSecret = (await reenroll.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("secret").GetString()!;
        var disabled = await client.PostAsJsonAsync("/api/auth/2fa/disable", new { code = TotpHelper.CurrentCode(newSecret) });
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);

        var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.True(await HasAuditAsync(app, "auth.totp.setup"));
        Assert.True(await HasAuditAsync(app, "auth.totp.disable"));
    }

    [Fact]
    public async Task TotpCode_CannotBeReusedAtLogin()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var username = "owner_totp_replay";
        await SetupAsync(client, username);
        var secret = TotpHelper.GenerateSecret();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = db.Users.Single();
            user.TotpSecret = secret;
            user.TotpEnabled = true;
            await db.SaveChangesAsync();
        }

        var code = TotpHelper.CurrentCode(secret);
        var first = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "password123", code });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "password123", code });
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }

    [Fact]
    public async Task MutationAudit_RecordsRouteAndStatusWithoutRequestBody()
    {
        using var app = NewApp(tenantKey: "audit-tenant");
        var client = app.CreateClient();
        var (access, _) = await SetupTokensAsync(client, "owner_mutation_audit");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        var created = await client.PostAsJsonAsync("/api/clients",
            new { name = "Secret Audit Client", gstin = "27AAPFU0939F1ZV" });
        created.EnsureSuccessStatusCode();

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == "mutation.POST");
        Assert.Equal("audit-tenant", audit.TenantKey);
        Assert.Equal("owner_mutation_audit", audit.UserName);
        Assert.Equal("Owner", audit.Role);
        Assert.Equal("api/clients", audit.Resource);
        Assert.Equal(StatusCodes.Status201Created, audit.StatusCode);
        var serialized = JsonSerializer.Serialize(audit);
        Assert.DoesNotContain("Secret Audit Client", serialized);
        Assert.DoesNotContain("27AAPFU0939F1ZV", serialized);
    }

    [Fact]
    public async Task AuthAudit_StampsTenantAndRole()
    {
        using var app = NewApp(tenantKey: "audit-tenant");
        var client = app.CreateClient();
        var (access, _) = await SetupTokensAsync(client, "owner_auth_audit");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "owner_auth_audit", password = "password123" })).EnsureSuccessStatusCode();

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == "auth.login");
        Assert.Equal("audit-tenant", audit.TenantKey);
        Assert.Equal("Owner", audit.Role);
    }

    [Fact]
    public async Task AuthAudit_HidesRowsFromOtherTenants()
    {
        using var app = NewApp(tenantKey: "audit-tenant");
        var client = app.CreateClient();
        var (access, _) = await SetupTokensAsync(client, "owner_audit_scope");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditLogs.AddRange(
                new AuditLog { TenantKey = "other-tenant", Action = "other.row", Resource = "x", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow },
                new AuditLog { TenantKey = "audit-tenant", Action = "mine.row", Resource = "x", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var response = await client.GetAsync("/api/auth/audit");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("mine.row", body);
        Assert.DoesNotContain("other.row", body);
    }

    [Fact]
    public async Task UnauthorizedMutation_IsAudited()
    {
        using var app = NewApp();
        var client = app.CreateClient();

        var denied = await client.DeleteAsync($"/api/clients/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.True(await HasAuditAsync(app, "mutation.DELETE"));
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == "mutation.DELETE");
        Assert.Null(audit.TenantKey);
        Assert.Null(audit.Role);
    }
}

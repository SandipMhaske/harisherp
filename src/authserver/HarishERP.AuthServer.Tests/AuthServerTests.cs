using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HarishERP.AuthServer.Areas.Admin.Controllers;
using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.AuthServer.Tests;

public sealed class AuthServerFixture : IDisposable
{
    public const string OwnerPassword = "Owner-pass-123";
    public WebApplicationFactory<Program> Factory { get; } = new AuthServerFactory();

    public AuthServerFixture()
    {
        var response = Factory.CreateClient().PostAsJsonAsync("/api/auth/setup", new
        {
            username = "owner",
            email = "owner@harisherp.local",
            name = "Owner",
            password = OwnerPassword
        }).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
    }

    public void Dispose() => Factory.Dispose();
}

public sealed class AuthServerTests : IClassFixture<AuthServerFixture>
{
    private readonly AuthServerFixture _fixture;

    public AuthServerTests(AuthServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Setup_issues_token_with_permission_claims()
    {
        var client = _fixture.Factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "owner",
            password = AuthServerFixture.OwnerPassword
        });
        login.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var claims = DecodePayload(CookieValue(login, "harish_at"));
        var permissions = claims.GetProperty("permission").EnumerateArray().Select(p => p.GetString()).ToArray();

        Assert.Contains("staff.view", permissions);
        Assert.Contains("report.view", permissions);
        Assert.False(claims.TryGetProperty("tenant_id", out _));
        Assert.False(json.RootElement.TryGetProperty("accessToken", out _));
        Assert.False(json.RootElement.TryGetProperty("refreshToken", out _));
        var userClaims = DecodeBase64Json(CookieValue(login, "harish_user"));
        Assert.Equal("Owner", userClaims.GetProperty("userName").GetString());
        Assert.Equal("Owner", userClaims.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_replay_revokes_the_family()
    {
        var client = CookieClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "owner",
            password = AuthServerFixture.OwnerPassword
        });
        login.EnsureSuccessStatusCode();
        var firstRefresh = CookieValue(login, "harish_rt");

        var rotated = await client.PostAsJsonAsync("/api/auth/refresh", new { });
        rotated.EnsureSuccessStatusCode();
        var secondRefresh = CookieValue(rotated, "harish_rt");
        Assert.NotEqual(firstRefresh, secondRefresh);

        // Replaying the consumed token must fail and kill the whole rotation chain.
        var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = firstRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        var afterReplay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = secondRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReplay.StatusCode);
    }

    [Fact]
    public async Task Totp_code_cannot_be_replayed()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        const string secret = "JBSWY3DPEHPK3PXP";

        var user = new AppUser { UserName = "totp-user", Email = "totp@harisherp.local", Name = "Totp", Role = "Owner", Active = true };
        (await users.CreateAsync(user, "Totp-pass-123")).Succeeded.ShouldBeTrue();
        db.TotpSecrets.Add(new TotpSecret { UserId = user.Id, SecretKey = secret, IsVerified = true, VerifiedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var client = _fixture.Factory.CreateClient();
        var code = Totp(secret);

        var first = await client.PostAsJsonAsync("/api/auth/login", new { username = "totp-user", password = "Totp-pass-123", totpCode = code });
        first.EnsureSuccessStatusCode();

        var replay = await client.PostAsJsonAsync("/api/auth/login", new { username = "totp-user", password = "Totp-pass-123", totpCode = code });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task Totp_disable_rejects_replayed_verification_code()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = "totp-replay-user", Email = "totp-replay@harisherp.local", Name = "Totp Replay", Role = "Owner", Active = true };
        (await users.CreateAsync(user, "Totp-pass-123")).Succeeded.ShouldBeTrue();

        var client = _fixture.Factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = "totp-replay-user", password = "Totp-pass-123" });
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CookieValue(login, "harish_at"));

        var setup = await client.PostAsync("/api/auth/2fa/setup", null);
        setup.EnsureSuccessStatusCode();
        using var setupJson = JsonDocument.Parse(await setup.Content.ReadAsStringAsync());
        var code = Totp(setupJson.RootElement.GetProperty("secret").GetString()!);

        var verify = await client.PostAsJsonAsync("/api/auth/2fa/verify", new { code });
        verify.EnsureSuccessStatusCode();

        var replay = await client.PostAsJsonAsync("/api/auth/2fa/disable", new { totpCode = code });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    [Fact]
    public async Task Provisioning_requires_the_shared_secret()
    {
        var client = _fixture.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/provisioning/owner", new
        {
            tenantKey = "acme", username = "acme-owner", password = "Acme-owner-123"
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Provisioned_owner_logs_in_only_with_its_company_code()
    {
        var client = _fixture.Factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/provisioning/owner")
        {
            Content = JsonContent.Create(new
            {
                tenantKey = "acme", username = "acme-owner", email = "acme-owner@acme.local",
                name = "Acme Owner", password = "Acme-owner-123"
            })
        };
        request.Headers.Add("X-Provisioning-Key", AuthServerFactory.ProvisioningSecret);
        var created = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenant = "acme", username = "acme-owner", password = "Acme-owner-123"
        });
        login.EnsureSuccessStatusCode();
        var claims = DecodePayload(CookieValue(login, "harish_at"));
        Assert.Equal("acme", claims.GetProperty("tenant_id").GetString());
        Assert.Equal("acme", DecodeBase64Json(CookieValue(login, "harish_user")).GetProperty("tenantKey").GetString());

        var wrongTenant = await client.PostAsJsonAsync("/api/auth/login", new
        {
            tenant = "other", username = "acme-owner", password = "Acme-owner-123"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongTenant.StatusCode);
    }

    [Fact]
    public async Task Same_owner_username_is_allowed_in_two_tenants()
    {
        // Own factory: this test deliberately creates users that would make the shared
        // fixture's global "owner" login ambiguous.
        using var factory = new AuthServerFactory();
        var client = factory.CreateClient();
        foreach (var (tenant, password) in new[] { ("alpha", "Alpha-owner-123"), ("beta", "Beta-owner-123") })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/provisioning/owner")
            {
                Content = JsonContent.Create(new { tenantKey = tenant, username = "owner", password })
            };
            request.Headers.Add("X-Provisioning-Key", AuthServerFactory.ProvisioningSecret);
            var created = await client.SendAsync(request);
            Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

            var login = await client.PostAsJsonAsync("/api/auth/login", new { tenant, username = "owner", password });
            login.EnsureSuccessStatusCode();
            var claims = DecodePayload(CookieValue(login, "harish_at"));
            Assert.Equal(tenant, claims.GetProperty("tenant_id").GetString());
        }
    }

    [Fact]
    public async Task Saas_tenant_owner_cannot_use_the_operator_console()
    {
        var client = _fixture.Factory.CreateClient();
        using var provision = new HttpRequestMessage(HttpMethod.Post, "/api/provisioning/owner")
        {
            Content = JsonContent.Create(new { tenantKey = "console", username = "console-user", password = "Console-pass-123" })
        };
        provision.Headers.Add("X-Provisioning-Key", AuthServerFactory.ProvisioningSecret);
        (await client.SendAsync(provision)).EnsureSuccessStatusCode();

        async Task<HttpResponseMessage> AdminLogin(string email, string password)
        {
            var page = await client.GetAsync("/Admin/Account/Login");
            page.EnsureSuccessStatusCode();
            var html = await page.Content.ReadAsStringAsync();
            var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            Assert.False(string.IsNullOrEmpty(token));
            return await client.PostAsync("/Admin/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["email"] = email,
                ["password"] = password,
                ["__RequestVerificationToken"] = token
            }));
        }

        // Legacy/single-tenant account (no TenantKey) keeps the console (auto-follows to Dashboard).
        var operatorLogin = await AdminLogin("owner@harisherp.local", AuthServerFixture.OwnerPassword);
        Assert.Contains("HarishERP Admin", await operatorLogin.Content.ReadAsStringAsync());

        // A tenant owner must not reach the global user list.
        var tenantLogin = await AdminLogin("console-user", "Console-pass-123");
        Assert.Equal(HttpStatusCode.OK, tenantLogin.StatusCode);
        Assert.Contains("Invalid login attempt", await tenantLogin.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_users_list_is_scoped_to_tenant_admin()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var tenantAdmin = new AppUser { UserName = "scope-admin", Name = "Scope Admin", Role = "Owner", Active = true, TenantKey = "scope-tenant", EmailConfirmed = true };
        (await users.CreateAsync(tenantAdmin, "Scope-pass-123")).Succeeded.ShouldBeTrue();
        var peer = new AppUser { UserName = "scope-peer", Name = "Peer", Role = "Staff", Active = true, TenantKey = "scope-tenant" };
        (await users.CreateAsync(peer, "Scope-pass-123")).Succeeded.ShouldBeTrue();
        var other = new AppUser { UserName = "scope-other", Name = "Other", Role = "Staff", Active = true, TenantKey = "other-tenant" };
        (await users.CreateAsync(other, "Scope-pass-123")).Succeeded.ShouldBeTrue();

        var controller = new UsersController(users, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = await scope.ServiceProvider.GetRequiredService<SignInManager<AppUser>>().CreateUserPrincipalAsync(tenantAdmin) }
        };

        var result = Assert.IsType<ViewResult>(await controller.Index(tenant: "other-tenant", q: null));
        var rows = Assert.IsAssignableFrom<IEnumerable<AppUser>>(result.Model).ToList();
        Assert.All(rows, u => Assert.Equal("scope-tenant", u.TenantKey));
        Assert.Contains(rows, u => u.UserName == "scope-peer");
        Assert.DoesNotContain(rows, u => u.UserName == "scope-other");
    }

    [Fact]
    public async Task Tenant_admin_cannot_mutate_global_roles_and_counts_are_scoped()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenant = $"roles-{suffix}";
        var admin = new AppUser { UserName = $"roles-admin-{suffix}", Name = "Roles Admin", Role = "Owner", Active = true, TenantKey = tenant, EmailConfirmed = true };
        var peer = new AppUser { UserName = $"roles-peer-{suffix}", Name = "Roles Peer", Role = "Staff", Active = true, TenantKey = tenant };
        var other = new AppUser { UserName = $"roles-other-{suffix}", Name = "Roles Other", Role = "Staff", Active = true, TenantKey = $"other-{suffix}" };
        (await users.CreateAsync(admin, "Roles-pass-123")).Succeeded.ShouldBeTrue();
        (await users.CreateAsync(peer, "Roles-pass-123")).Succeeded.ShouldBeTrue();
        (await users.CreateAsync(other, "Roles-pass-123")).Succeeded.ShouldBeTrue();

        var role = new IdentityRole($"scoped-{suffix}");
        (await roles.CreateAsync(role)).Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(admin, role.Name!)).Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(peer, role.Name!)).Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(other, role.Name!)).Succeeded.ShouldBeTrue();

        var controller = new RolesController(roles, users);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = await scope.ServiceProvider.GetRequiredService<SignInManager<AppUser>>().CreateUserPrincipalAsync(admin) }
        };

        Assert.IsType<ViewResult>(await controller.Index());
        var counts = Assert.IsAssignableFrom<IDictionary<string, int>>((object)controller.ViewBag.RoleUserCounts);
        Assert.Equal(2, counts[role.Id]);
        Assert.False((bool)controller.ViewBag.CanManage);

        Assert.IsType<ForbidResult>(await controller.Create("new-global-role"));
        Assert.IsType<ForbidResult>(await controller.Edit(role.Id));
        Assert.IsType<ForbidResult>(await controller.Edit(role.Id, "renamed-global-role"));
        Assert.IsType<ForbidResult>(await controller.Delete(role.Id));

        Assert.Null(await roles.FindByNameAsync("new-global-role"));
        var unchanged = await roles.FindByIdAsync(role.Id);
        Assert.NotNull(unchanged);
        Assert.Equal(role.Name, unchanged!.Name);
        await roles.DeleteAsync(unchanged);
    }

    [Fact]
    public async Task Admin_dashboard_counts_only_the_tenant_admins_own_users()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenant = $"dash-{suffix}";
        var admin = new AppUser { UserName = $"dash-admin-{suffix}", Name = "Dash Admin", Role = "Owner", Active = true, TenantKey = tenant, EmailConfirmed = true };
        var peer = new AppUser { UserName = $"dash-peer-{suffix}", Name = "Dash Peer", Role = "Staff", Active = true, TenantKey = tenant };
        var other = new AppUser { UserName = $"dash-other-{suffix}", Name = "Dash Other", Role = "Staff", Active = true, TenantKey = $"other-{suffix}" };
        (await users.CreateAsync(admin, "Dash-pass-123")).Succeeded.ShouldBeTrue();
        (await users.CreateAsync(peer, "Dash-pass-123")).Succeeded.ShouldBeTrue();
        (await users.CreateAsync(other, "Dash-pass-123")).Succeeded.ShouldBeTrue();
        db.RefreshTokens.AddRange(
            new RefreshToken { UserId = peer.Id, Token = "dash-peer-token", ExpiresAt = DateTime.UtcNow.AddHours(1) },
            new RefreshToken { UserId = other.Id, Token = "dash-other-token", ExpiresAt = DateTime.UtcNow.AddHours(1) });
        await db.SaveChangesAsync();

        var controller = new DashboardController(users, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(), db);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = await scope.ServiceProvider.GetRequiredService<SignInManager<AppUser>>().CreateUserPrincipalAsync(admin) }
        };

        Assert.IsType<ViewResult>(await controller.Index());
        Assert.Equal(2, controller.ViewBag.TotalUsers);
        Assert.Equal(2, controller.ViewBag.ActiveUsers);
        Assert.Equal(2, controller.ViewBag.TenantUsers);
        Assert.Equal(1, controller.ViewBag.ActiveSessions);
        var recent = Assert.IsAssignableFrom<IEnumerable<AppUser>>((object)controller.ViewBag.RecentUsers).ToList();
        Assert.Equal(2, recent.Count);
        Assert.All(recent, u => Assert.Equal(tenant, u.TenantKey));
    }

    [Fact]
    public async Task Refresh_and_logout_use_the_http_only_cookie()
    {
        var client = _fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "owner",
            password = AuthServerFixture.OwnerPassword
        });
        login.EnsureSuccessStatusCode();

        var loginSetCookies = login.Headers.GetValues("Set-Cookie").ToArray();
        Assert.Contains(loginSetCookies, h => h.StartsWith("harish_at=") && h.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(loginSetCookies, h => h.StartsWith("harish_rt=") && h.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(loginSetCookies, h => h.StartsWith("harish_user=") && !h.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        using (var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync()))
        {
            Assert.False(loginJson.RootElement.TryGetProperty("accessToken", out _));
            Assert.False(loginJson.RootElement.TryGetProperty("refreshToken", out _));
        }
        var firstRefresh = CookieValue(login, "harish_rt");

        // The access cookie authenticates AuthServer API calls without an Authorization header.
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        // The browser sends no body token; the cookie alone authenticates refresh.
        var rotated = await client.PostAsJsonAsync("/api/auth/refresh", new { });
        rotated.EnsureSuccessStatusCode();
        using (var rotatedJson = JsonDocument.Parse(await rotated.Content.ReadAsStringAsync()))
        {
            Assert.False(rotatedJson.RootElement.TryGetProperty("accessToken", out _));
            Assert.False(rotatedJson.RootElement.TryGetProperty("refreshToken", out _));
        }
        var secondRefresh = CookieValue(rotated, "harish_rt");
        Assert.NotEqual(firstRefresh, secondRefresh);

        var loggedOut = await client.PostAsJsonAsync("/api/auth/logout", new { });
        loggedOut.EnsureSuccessStatusCode();
        Assert.Contains(loggedOut.Headers.GetValues("Set-Cookie"), h => h.StartsWith("harish_at=") && h.Contains("expires=", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/refresh", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = secondRefresh })).StatusCode);
    }

    [Fact]
    public async Task Sso_pkce_exchange_moves_tokens_into_httponly_cookies()
    {
        var client = CookieClient(allowAutoRedirect: false);
        var loginPage = await client.GetAsync("/Admin/Account/Login");
        loginPage.EnsureSuccessStatusCode();
        var html = await loginPage.Content.ReadAsStringAsync();
        var antiforgery = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(antiforgery));
        var signedIn = await client.PostAsync("/Admin/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["email"] = "owner@harisherp.local",
            ["password"] = AuthServerFixture.OwnerPassword,
            ["__RequestVerificationToken"] = antiforgery
        }));
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);

        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        const string redirectUri = "https://app.example.com/auth/callback";
        var authorizeUrl = "/connect/authorize?" + string.Join("&", new Dictionary<string, string>
        {
            ["client_id"] = "harisherp-spa",
            ["response_type"] = "code",
            ["redirect_uri"] = redirectUri,
            ["scope"] = "openid profile email roles harisherp_api",
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["state"] = "sso-test-state"
        }.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
        var authorize = await client.GetAsync(authorizeUrl);
        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        var location = authorize.Headers.Location!.ToString();
        Assert.StartsWith(redirectUri, location);
        var code = System.Web.HttpUtility.ParseQueryString(new Uri(location).Query)["code"];
        Assert.False(string.IsNullOrEmpty(code));

        var exchange = await client.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = "harisherp-spa",
            ["code"] = code!,
            ["redirect_uri"] = redirectUri,
            ["code_verifier"] = verifier
        }));
        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        using (var json = JsonDocument.Parse(await exchange.Content.ReadAsStringAsync()))
        {
            Assert.False(json.RootElement.TryGetProperty("access_token", out _));
            Assert.False(json.RootElement.TryGetProperty("refresh_token", out _));
            Assert.False(json.RootElement.TryGetProperty("id_token", out _));
        }
        var setCookies = exchange.Headers.GetValues("Set-Cookie").ToArray();
        Assert.Contains(setCookies, h => h.StartsWith("harish_at=") && h.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(setCookies, h => h.StartsWith("harish_user=") && !h.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        var userClaims = DecodeBase64Json(CookieValue(exchange, "harish_user"));
        Assert.Equal("Owner", userClaims.GetProperty("userName").GetString());
        Assert.Equal("Owner", userClaims.GetProperty("role").GetString());

        // Discovery + JWKS must publish the key that signed the SSO token so API resource servers can validate it.
        var discoveryResponse = await client.GetAsync("/.well-known/openid-configuration");
        discoveryResponse.EnsureSuccessStatusCode();
        using var discovery = JsonDocument.Parse(await discoveryResponse.Content.ReadAsStringAsync());
        var discoveryRoot = discovery.RootElement;
        var issuer = discoveryRoot.GetProperty("issuer").GetString();
        Assert.False(string.IsNullOrWhiteSpace(issuer));
        Assert.EndsWith("/connect/authorize", discoveryRoot.GetProperty("authorization_endpoint").GetString());
        Assert.EndsWith("/connect/token", discoveryRoot.GetProperty("token_endpoint").GetString());
        var jwksUri = discoveryRoot.GetProperty("jwks_uri").GetString();
        Assert.EndsWith("/.well-known/jwks", jwksUri);
        var jwksResponse = await client.GetAsync(new Uri(jwksUri!).PathAndQuery);
        jwksResponse.EnsureSuccessStatusCode();
        var jwks = new Microsoft.IdentityModel.Tokens.JsonWebKeySet(await jwksResponse.Content.ReadAsStringAsync());
        var signingKeys = jwks.GetSigningKeys().ToList();
        Assert.NotEmpty(signingKeys);
        var validated = await new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().ValidateTokenAsync(
            CookieValue(exchange, "harish_at"),
            new Microsoft.IdentityModel.Tokens.TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = "harisherp-api",
                ValidateLifetime = true,
                IssuerSigningKeys = signingKeys
            });
        Assert.True(validated.IsValid, validated.Exception?.ToString());

        // The SPA session has no refresh token, even though the MVC session allows re-authorization.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/refresh", new { })).StatusCode);
    }

    [Fact]
    public void InvalidForwardedProxyConfig_FailsStartup()
    {
        using var factory = new AuthServerFactory();
        using var app = factory.WithWebHostBuilder(b =>
            b.UseSetting("ForwardedHeaders:KnownProxies:0", "not-an-ip"));
        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("KnownProxies", ex.ToString());
    }

    [Fact]
    public void SharedDatabaseTenancy_FailsStartup()
    {
        using var factory = new AuthServerFactory();
        using var app = factory.WithWebHostBuilder(b =>
            b.UseSetting("Tenancy:SharedDatabase", "true"));
        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("SharedDatabase", ex.ToString());
    }

    [Fact]
    public async Task Employee_link_is_returned_by_accounts_and_emitted_in_tokens()
    {
        using var factory = new AuthServerFactory();
        var client = factory.CreateClient();
        var setup = await client.PostAsJsonAsync("/api/auth/setup", new
        {
            username = "owner",
            email = "owner-employee@harisherp.local",
            name = "Owner",
            password = AuthServerFixture.OwnerPassword
        });
        setup.EnsureSuccessStatusCode();

        var ownerLogin = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "owner",
            password = AuthServerFixture.OwnerPassword
        });
        ownerLogin.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CookieValue(ownerLogin, "harish_at"));

        var employeeId = Guid.NewGuid().ToString();
        var create = await client.PostAsJsonAsync("/api/auth/accounts", new
        {
            username = "driver",
            email = "driver@harisherp.local",
            name = "Driver",
            password = "Driver-pass-123",
            role = "Employee",
            employeeId
        });
        create.EnsureSuccessStatusCode();

        var accounts = await client.GetFromJsonAsync<JsonElement>("/api/auth/accounts");
        var driver = accounts.EnumerateArray().Single(u => u.GetProperty("userName").GetString() == "driver");
        Assert.Equal(employeeId, driver.GetProperty("employeeId").GetString());

        var driverClient = factory.CreateClient();
        var login = await driverClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "driver",
            password = "Driver-pass-123"
        });
        login.EnsureSuccessStatusCode();
        var claims = DecodePayload(CookieValue(login, "harish_at"));
        Assert.Equal(employeeId, claims.GetProperty("employee_id").GetString());
    }

    private HttpClient CookieClient(bool allowAutoRedirect = true) =>
        _fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = allowAutoRedirect
        });

    private static string CookieValue(HttpResponseMessage response, string name)
    {
        var header = response.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith(name + "=", StringComparison.Ordinal));
        var pair = header.Split(';', 2)[0];
        return Uri.UnescapeDataString(pair[(name.Length + 1)..]);
    }

    private static JsonElement DecodeBase64Json(string value)
    {
        var payload = value.Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        return JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static JsonElement DecodePayload(string token)
    {
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        return JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }

    private static string Totp(string base32)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = 0;
        var value = 0;
        var bytes = new List<byte>();
        foreach (var c in base32.ToUpperInvariant())
        {
            var index = alphabet.IndexOf(c);
            if (index < 0) continue;
            value = (value << 5) | index;
            bits += 5;
            if (bits < 8) continue;
            bytes.Add((byte)((value >> (bits - 8)) & 0xFF));
            bits -= 8;
        }

        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);

        using var hmac = new HMACSHA1(bytes.ToArray());
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | ((hash[offset + 1] & 0xFF) << 16) |
                     ((hash[offset + 2] & 0xFF) << 8) | (hash[offset + 3] & 0xFF);
        return (binary % 1_000_000).ToString("D6");
    }
}

internal static class AssertExtensions
{
    public static void ShouldBeTrue(this bool value) => Assert.True(value);
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class RecoveryCodeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    public RecoveryCodeTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private WebApplicationFactory<Program> NewApp()
    {
        var dbName = $"recovery-codes-{Guid.NewGuid():N}";
        return _factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            var type = typeof(AppDbContext);
            var descriptors = services.Where(d =>
                d.ServiceType == type ||
                (d.ServiceType.IsGenericType &&
                 (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                  d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                 d.ServiceType.GetGenericArguments().Contains(type))).ToList();
            foreach (var d in descriptors) services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        }));
    }

    [Fact]
    public async Task RecoveryCodes_AreHashedSingleUse_AndRegenerationReplacesTheSet()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var setup = await client.PostAsJsonAsync("/api/auth/setup",
            new { username = "owner_recovery", password = "password123", email = "owner_recovery@b.com", name = "Owner" });
        setup.EnsureSuccessStatusCode();
        var token = (await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var totpSetup = await client.PostAsJsonAsync("/api/auth/2fa/setup", new { code = (string?)null });
        totpSetup.EnsureSuccessStatusCode();
        var totpBody = await totpSetup.Content.ReadFromJsonAsync<JsonElement>();
        var secret = totpBody.GetProperty("secret").GetString()!;
        var codes = totpBody.GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!).ToArray();
        Assert.Equal(10, codes.Length);

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(10, await db.RecoveryCodes.CountAsync());
            Assert.DoesNotContain(await db.RecoveryCodes.ToListAsync(), c => codes.Contains(c.CodeHash));
        }

        var verify = await client.PostAsJsonAsync("/api/auth/2fa/verify", new { code = TotpHelper.CurrentCode(secret) });
        verify.EnsureSuccessStatusCode();

        client.DefaultRequestHeaders.Authorization = null;
        var challenge = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_recovery", password = "password123" });
        challenge.EnsureSuccessStatusCode();
        Assert.True((await challenge.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("twoFactorRequired").GetBoolean());

        var used = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_recovery", password = "password123", code = codes[0].ToLowerInvariant() });
        used.EnsureSuccessStatusCode();
        Assert.NotEmpty((await used.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!);

        var replay = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_recovery", password = "password123", code = codes[0] });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        using (var check = app.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.NotNull((await db.RecoveryCodes.SingleAsync(c => c.UsedAtUtc != null)).UsedAtUtc);
            Assert.Contains(db.AuditLogs, a => a.Action == "auth.recovery-code.use");
        }

        using (var reset = app.Services.CreateScope())
        {
            var db = reset.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserName == "owner_recovery");
            user.TotpLastCounter -= 1;
            await db.SaveChangesAsync();
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var again = await client.PostAsJsonAsync("/api/auth/2fa/setup", new { code = TotpHelper.CurrentCode(secret) });
        again.EnsureSuccessStatusCode();
        var nextCodes = (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("recoveryCodes")
            .EnumerateArray().Select(c => c.GetString()!).ToArray();
        Assert.Equal(10, nextCodes.Length);
        Assert.Empty(nextCodes.Intersect(codes));
        using var final = app.Services.CreateScope();
        var finalDb = final.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(10, await finalDb.RecoveryCodes.CountAsync(c => c.UsedAtUtc == null));
    }

    [Fact]
    public async Task RecoveryCodes_RegenerationRequiresCurrentTotp_AndReplacesOnlyTheCodes()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var setup = await client.PostAsJsonAsync("/api/auth/setup",
            new { username = "owner_regen", password = "password123", email = "owner_regen@b.com", name = "Owner" });
        setup.EnsureSuccessStatusCode();
        var token = (await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var totpSetup = await client.PostAsJsonAsync("/api/auth/2fa/setup", new { code = (string?)null });
        totpSetup.EnsureSuccessStatusCode();
        var totpBody = await totpSetup.Content.ReadFromJsonAsync<JsonElement>();
        var secret = totpBody.GetProperty("secret").GetString()!;
        var codes = totpBody.GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!).ToArray();
        (await client.PostAsJsonAsync("/api/auth/2fa/verify", new { code = TotpHelper.CurrentCode(secret) })).EnsureSuccessStatusCode();

        client.DefaultRequestHeaders.Authorization = null;
        var challenge = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_regen", password = "password123" });
        challenge.EnsureSuccessStatusCode();
        Assert.True((await challenge.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("twoFactorRequired").GetBoolean());
        var loggedIn = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_regen", password = "password123", code = codes[0] });
        loggedIn.EnsureSuccessStatusCode();
        token = (await loggedIn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var missingCode = await client.PostAsJsonAsync("/api/auth/2fa/recovery-codes", new { code = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, missingCode.StatusCode);

        using (var reset = app.Services.CreateScope())
        {
            var db = reset.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserName == "owner_regen");
            user.TotpLastCounter -= 1;
            await db.SaveChangesAsync();
            Assert.Equal(1, await db.RefreshTokens.CountAsync(t => !t.Revoked));
        }

        var wrongCode = await client.PostAsJsonAsync("/api/auth/2fa/recovery-codes", new { code = "not-a-code" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongCode.StatusCode);

        var regenerate = await client.PostAsJsonAsync("/api/auth/2fa/recovery-codes", new { code = TotpHelper.CurrentCode(secret) });
        regenerate.EnsureSuccessStatusCode();
        var nextCodes = (await regenerate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("recoveryCodes")
            .EnumerateArray().Select(c => c.GetString()!).ToArray();
        Assert.Equal(10, nextCodes.Length);
        Assert.Empty(nextCodes.Intersect(codes));

        using (var check = app.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserName == "owner_regen");
            Assert.Equal(secret, user.TotpSecret);
            Assert.True(user.TotpEnabled);
            Assert.Equal(10, await db.RecoveryCodes.CountAsync(c => c.UserId == user.Id && c.UsedAtUtc == null));
            Assert.Equal(0, await db.RefreshTokens.CountAsync(t => !t.Revoked));
            Assert.Contains(db.AuditLogs, a => a.Action == "auth.recovery-code.regenerate");
        }

        client.DefaultRequestHeaders.Authorization = null;
        var oldCode = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_regen", password = "password123", code = codes[1] });
        Assert.Equal(HttpStatusCode.Unauthorized, oldCode.StatusCode);
        var newCode = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "owner_regen", password = "password123", code = nextCodes[0] });
        newCode.EnsureSuccessStatusCode();
        Assert.NotEmpty((await newCode.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!);
    }
}

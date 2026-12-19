using HarishERP.AuthServer.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HarishERP.AuthServer.Tests;

public sealed class AuthServerFactory : WebApplicationFactory<Program>
{
    public const string ProvisioningSecret = "test-provisioning-secret";
    private readonly string _database = $"auth-tests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.UseSetting("ConnectionStrings:AuthConnection", "Server=unused;Database=unused");
        builder.UseSetting("Jwt:Key", "test-only-jwt-signing-key-32-chars-minimum!");
        builder.UseSetting("OpenIddict:ApiClientSecret", "test-only-api-client-secret");
        builder.UseSetting("OpenIddict:SpaRedirectUris:0", "https://app.example.com/auth/callback");
        builder.UseSetting("OpenIddict:SpaPostLogoutRedirectUris:0", "https://app.example.com/");
        builder.UseSetting("AngularAppUrl", "http://localhost:4200");
        builder.UseSetting("Provisioning:SharedSecret", ProvisioningSecret);
        // The shared fixture exercises many auth calls from one test IP; production keeps the 10/min default.
        builder.UseSetting("Security:AuthRateLimitPerMinute", "1000");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AuthDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AuthDbContext>>();
            services.RemoveAll<AuthDbContext>();
            services.AddDbContext<AuthDbContext>(options => options.UseInMemoryDatabase(_database));
        });
    }
}

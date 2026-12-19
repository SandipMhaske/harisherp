using HarishERP.AuthServer.Data;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace HarishERP.AuthServer.Services;

public class OpenIddictSeeder
{
    private readonly IServiceProvider _serviceProvider;

    public OpenIddictSeeder(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task SeedAsync(bool migrate = true)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        // DB-first deployments apply database/migrations/authserver.sql and set Database:AutoMigrate=false.
        if (!context.Database.IsRelational()) await context.Database.EnsureCreatedAsync();
        else if (migrate) await context.Database.MigrateAsync();

        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var spaClientId = config["OpenIddict:SpaClientId"];
        var angularClientId = config["OpenIddict:AngularClientId"];
        var apiClientId = config["OpenIddict:ApiClientId"];
        var apiScope = config["OpenIddict:ApiScope"];
        var apiResource = config["OpenIddict:ApiResource"];
        if (new[] { spaClientId, angularClientId, apiClientId, apiScope, apiResource }.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("OpenIddict client IDs, scope and resource must be configured.");

        // Register the Angular SPA client (code + PKCE; no implicit/password for SPA).
        var spaRedirects = (config.GetSection("OpenIddict:SpaRedirectUris").Get<string[]>() ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var spaPostLogout = (config.GetSection("OpenIddict:SpaPostLogoutRedirectUris").Get<string[]>() ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (spaRedirects.Length == 0 || spaPostLogout.Length == 0)
            throw new InvalidOperationException("OpenIddict:SpaRedirectUris and OpenIddict:SpaPostLogoutRedirectUris must be configured.");

        var spa = await manager.FindByClientIdAsync(spaClientId!);
        var spaDescriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = spaClientId,
            ClientType = OpenIddictConstants.ClientTypes.Public,
            ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
            DisplayName = "HarishERP Angular SPA",
            Requirements = { OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange }
        };
        foreach (var uri in spaRedirects) spaDescriptor.RedirectUris.Add(new Uri(uri));
        foreach (var uri in spaPostLogout) spaDescriptor.PostLogoutRedirectUris.Add(new Uri(uri));
        foreach (var p in new[]
        {
            OpenIddictConstants.Permissions.Endpoints.Authorization,
            OpenIddictConstants.Permissions.Endpoints.Token,
            OpenIddictConstants.Permissions.Endpoints.Logout,
            OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
            OpenIddictConstants.Permissions.ResponseTypes.Code,
            OpenIddictConstants.Permissions.Scopes.Email,
            OpenIddictConstants.Permissions.Scopes.Profile,
            OpenIddictConstants.Permissions.Scopes.Roles,
            OpenIddictConstants.Permissions.Prefixes.Scope + apiScope
            // No offline_access/refresh token for the browser SPA; re-auth uses the MVC session.
        }) spaDescriptor.Permissions.Add(p);

        if (spa is null) await manager.CreateAsync(spaDescriptor);
        else await manager.UpdateAsync(spa, spaDescriptor);

        // Register the BLAAngular-style client (password flow only, for direct API access)
        if (await manager.FindByClientIdAsync(angularClientId!) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = angularClientId,
                ClientType = OpenIddictConstants.ClientTypes.Public,
                ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                DisplayName = "HarishERP Angular Client",
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.Endpoints.Logout,
                    OpenIddictConstants.Permissions.GrantTypes.Password,
                    OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                    OpenIddictConstants.Permissions.Scopes.Email,
                    OpenIddictConstants.Permissions.Scopes.Profile,
                    OpenIddictConstants.Permissions.Scopes.Roles,
                    OpenIddictConstants.Permissions.Prefixes.Scope + apiScope,
                    OpenIddictConstants.Permissions.Prefixes.Scope + "offline_access"
                }
            });
        }

        // Register the HarishERP API as a resource (secret from config; rotate existing DB row).
        var apiSecret = config["OpenIddict:ApiClientSecret"];
        if (string.IsNullOrWhiteSpace(apiSecret) ||
            apiSecret.StartsWith("REPLACE_", StringComparison.Ordinal) ||
            apiSecret.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("OpenIddict:ApiClientSecret must be configured.");
        var apiClient = await manager.FindByClientIdAsync(apiClientId!);
        var apiDescriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = apiClientId,
            ClientType = OpenIddictConstants.ClientTypes.Confidential,
            ClientSecret = apiSecret,
            DisplayName = "HarishERP API Resource",
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Introspection
            }
        };
        if (apiClient is null) await manager.CreateAsync(apiDescriptor);
        else await manager.UpdateAsync(apiClient, apiDescriptor);

        // Register scopes
        var scopeManager = scope.ServiceProvider.GetRequiredService<IOpenIddictScopeManager>();
        if (await scopeManager.FindByNameAsync(apiScope!) is null)
        {
            await scopeManager.CreateAsync(new OpenIddictScopeDescriptor
            {
                Name = apiScope,
                DisplayName = "HarishERP API Access",
                Description = "Access to HarishERP business API",
                Resources = { apiResource! }
            });
        }
    }
}

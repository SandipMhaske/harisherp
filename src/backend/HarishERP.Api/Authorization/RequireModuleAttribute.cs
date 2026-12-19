using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace HarishERP.Api.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequireModuleAttribute(string module) : AuthorizeAttribute($"module:{module}");

public sealed record ModuleRequirement(string Module) : IAuthorizationRequirement;

public sealed class ModuleHandler(IConfiguration configuration, ILiveEntitlementService entitlements, IPlatformSupportGrantValidator supportGrants)
    : AuthorizationHandler<ModuleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ModuleRequirement requirement)
    {
        var tenantKey = context.User.FindFirst("tenant_id")?.Value ?? configuration["Tenancy:Key"];
        var httpContext = (context.Resource as HttpContext);
        var ct = httpContext?.RequestAborted ?? CancellationToken.None;

        // PlatformSupport is not Owner/Admin and needs a customer-authorised, unexpired, unrevoked, narrow-scope grant.
        if (context.User.IsInRole("PlatformSupport"))
        {
            if (await supportGrants.HasSupportGrantAsync(context.User, tenantKey, requirement.Module, ct))
                context.Succeed(requirement);
            return;
        }

        // No configured modules means a single-tenant on-prem deployment: keep it working.
        if (string.IsNullOrWhiteSpace(configuration["Tenancy:EnabledModules"]))
        {
            context.Succeed(requirement);
            return;
        }
        // Tokens issued before the gate was configured carry neither marker nor module claims: fail closed.
        if (!context.User.HasClaim("module_cfg", "1") ||
            !context.User.FindAll("module").Any(c => string.Equals(c.Value, requirement.Module, StringComparison.OrdinalIgnoreCase)))
            return;

        if (await entitlements.IsModuleEnabledAsync(tenantKey, requirement.Module, ct))
            context.Succeed(requirement);
    }
}

public sealed class ModulePolicyProvider(IOptions<AuthorizationOptions> options) : IAuthorizationPolicyProvider
{
    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith("module:", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new ModuleRequirement(policyName["module:".Length..]))
                .Build());
        var policy = options.Value.GetPolicy(policyName)
            ?? throw new InvalidOperationException($"No authorization policy named '{policyName}'.");
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => Task.FromResult(options.Value.DefaultPolicy);
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => Task.FromResult(options.Value.FallbackPolicy);
}

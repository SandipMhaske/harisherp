using HarishERP.AuthServer.Authorization;
using HarishERP.AuthServer.Models;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace HarishERP.AuthServer.Services;

public interface ITokenService
{
    string GenerateAccessToken(AppUser user, IList<string> roles);
    string GenerateRefreshToken();
    ClaimsPrincipal? ValidateAccessToken(string token);
}

public class TokenService : ITokenService
{
    private readonly IConfiguration _config;
    private readonly SymmetricSecurityKey _key;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expiryMinutes;

    public TokenService(IConfiguration config)
    {
        _config = config;
        var keyString = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(keyString))
            throw new InvalidOperationException("Jwt:Key must be configured (Jwt__Key).");
        _issuer = _config["Jwt:Issuer"] ?? throw new InvalidOperationException("Jwt:Issuer must be configured.");
        _audience = _config["Jwt:Audience"] ?? throw new InvalidOperationException("Jwt:Audience must be configured.");
        if (!int.TryParse(_config["Jwt:AccessMinutes"] ?? _config["Jwt:ExpireMinutes"], out _expiryMinutes) || _expiryMinutes <= 0)
            throw new InvalidOperationException("Jwt:AccessMinutes must be a positive integer.");
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
    }

    public string GenerateAccessToken(AppUser user, IList<string> roles)
    {
        var issuer = _issuer;
        var audience = _audience;
        var expiryMinutes = _expiryMinutes;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.UserName ?? string.Empty),
            new(ClaimTypes.NameIdentifier, user.Id),
            new("name", user.Name),
            new("role", user.Role),
            new("branch_id", user.BranchId ?? string.Empty),
            new("employee_id", user.EmployeeId ?? string.Empty)
        };

        // Add role from user.Role property
        if (!roles.Contains(user.Role)) roles.Add(user.Role);

        foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            claims.Add(new(ClaimTypes.Role, role));
        }

        // HarishERP.Api authorizes with permission claims, not role names.
        foreach (var permission in AuthPermissions.ForRole(user.Role))
            claims.Add(new("permission", permission));

        var tenantKey = string.IsNullOrWhiteSpace(user.TenantKey) ? _config["Tenancy:Key"] : user.TenantKey;
        if (!string.IsNullOrWhiteSpace(tenantKey))
            claims.Add(new("tenant_id", tenantKey));
        var modules = _config["Tenancy:EnabledModules"];
        if (!string.IsNullOrWhiteSpace(modules))
        {
            claims.Add(new("module_cfg", "1"));
            foreach (var module in modules.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                claims.Add(new("module", module));
        }

        var creds = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256Signature);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        return Convert.ToBase64String(Guid.NewGuid().ToByteArray())
            + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    }

    public ClaimsPrincipal? ValidateAccessToken(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        try
        {
            return handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _issuer,
                ValidAudience = _audience,
                IssuerSigningKey = _key,
                ClockSkew = TimeSpan.FromMinutes(1)
            }, out _);
        }
        catch
        {
            return null;
        }
    }
}

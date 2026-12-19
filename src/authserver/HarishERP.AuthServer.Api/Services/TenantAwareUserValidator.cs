using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HarishERP.AuthServer.Services;

/// <summary>
/// Identity's built-in validator treats usernames as globally unique. In SaaS one auth database
/// serves many tenants and every tenant may have an "owner", so uniqueness is scoped by TenantKey.
/// </summary>
public sealed class TenantAwareUserValidator(
    AuthDbContext db, IOptions<IdentityOptions> options) : IUserValidator<AppUser>
{
    public async Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user)
    {
        var errors = new List<IdentityError>();

        var allowed = options.Value.User.AllowedUserNameCharacters;
        if (allowed is not null && user.UserName?.Any(c => !allowed.Contains(c)) == true)
        {
            errors.Add(Describe("InvalidUserName",
                $"Username '{user.UserName}' is invalid, can only contain letters or digits."));
        }

        var tenant = user.TenantKey ?? string.Empty;
        var normalized = manager.NormalizeName(user.UserName);
        if (!string.IsNullOrEmpty(normalized)
            && await db.Users.AnyAsync(u => u.Id != user.Id && u.TenantKey == tenant && u.NormalizedUserName == normalized))
        {
            errors.Add(Describe("DuplicateUserName", $"Username '{user.UserName}' is already taken."));
        }

        var email = await manager.GetEmailAsync(user);
        if (options.Value.User.RequireUniqueEmail && !string.IsNullOrEmpty(email))
        {
            var normalizedEmail = manager.NormalizeEmail(email);
            if (await db.Users.AnyAsync(u => u.Id != user.Id && u.TenantKey == tenant && u.NormalizedEmail == normalizedEmail))
            {
                errors.Add(Describe("DuplicateEmail", $"Email '{email}' is already taken."));
            }
        }

        return errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed(errors.ToArray());
    }

    private static IdentityError Describe(string code, string description) =>
        new() { Code = code, Description = description };
}

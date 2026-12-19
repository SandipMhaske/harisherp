using HarishERP.AuthServer.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.AuthServer.Data;

public class AuthDbContext : IdentityDbContext<AppUser>
{
    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options) { }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TotpSecret> TotpSecrets => Set<TotpSecret>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.UseOpenIddict();

        // SaaS: one auth database serves many tenants, so a username/email is unique per tenant,
        // not globally. Single-tenant installs keep the legacy empty key.
        modelBuilder.Entity<AppUser>(u =>
        {
            u.Property(x => x.TenantKey).HasMaxLength(64).IsRequired().HasDefaultValue("");
            // A username is unique per tenant, not globally. Identity's global unique index is relaxed.
            u.HasIndex(x => x.NormalizedUserName).HasDatabaseName("UserNameIndex").IsUnique(false);
            u.HasIndex(x => new { x.TenantKey, x.NormalizedUserName })
                .HasDatabaseName("IX_AspNetUsers_TenantKey_UserName").IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(rt =>
        {
            rt.ToTable("refresh_tokens");
            rt.HasKey(x => x.Id);
            // Legacy rows keep a plaintext Token; new rows store only TokenHash.
            rt.HasIndex(x => x.Token);
            rt.HasIndex(x => x.TokenHash).IsUnique().HasFilter("[TokenHash] IS NOT NULL");
            rt.HasIndex(x => x.UserId);
            rt.Property(x => x.Token).IsRequired().HasMaxLength(512);
            rt.Property(x => x.TokenHash).HasMaxLength(64);
            rt.Property(x => x.ExpiresAt).IsRequired();
        });

        modelBuilder.Entity<TotpSecret>(t =>
        {
            t.ToTable("totp_secrets");
            t.HasKey(x => x.Id);
            t.HasIndex(x => x.UserId).IsUnique();
            t.Property(x => x.SecretKey).IsRequired().HasMaxLength(128);
        });

        modelBuilder.Entity<AuditLog>(a =>
        {
            a.ToTable("audit_logs");
            a.HasKey(x => x.Id);
            a.Property(x => x.Action).IsRequired().HasMaxLength(50);
            a.Property(x => x.Resource).IsRequired().HasMaxLength(50);
            a.Property(x => x.Summary).HasMaxLength(500);
            a.Property(x => x.CreatedAt).IsRequired();
        });
    }
}

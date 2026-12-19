-- One-off: copy HarishERP tenant users (with password hashes) into the standalone
-- AuthServer database so existing logins keep working after the auth cutover.
-- Safe to re-run: existing AuthServer usernames are skipped.
--
-- Usage:
--   sqlcmd -S "(localdb)\mssqlLocalDB" -E -d AuthServer_Dev -v TenantDb="HarishERP" -i migrate-tenant-users-to-authserver.sql
--
-- Back up AuthServer_Dev first (see deployment/scripts). Never run this against
-- a database other than the intended AuthServer DB.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
BEGIN TRAN;

-- Roles used by HarishERP.Api authorization policies.
INSERT INTO dbo.AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
SELECT LOWER(NEWID()), r, UPPER(r), LOWER(NEWID())
FROM (VALUES ('Owner'), ('Admin'), ('HR'), ('Accountant'), ('Approver'), ('Employee'), ('Staff')) AS roles(r)
WHERE NOT EXISTS (SELECT 1 FROM dbo.AspNetRoles ar WHERE ar.NormalizedName = UPPER(r));

INSERT INTO dbo.AspNetUsers
    (Id, Name, EmployeeId, Active, CreatedAt, Role, UserName, NormalizedUserName,
     Email, NormalizedEmail, EmailConfirmed, PasswordHash, SecurityStamp, ConcurrencyStamp,
     PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnd, LockoutEnabled, AccessFailedCount)
SELECT
    u.Id,
    ISNULL(NULLIF(u.DisplayName, ''), u.UserName),
    CASE WHEN u.EmployeeId IS NULL THEN NULL ELSE CONVERT(nvarchar(36), u.EmployeeId) END,
    1,
    SYSUTCDATETIME(),
    ISNULL(NULLIF(u.Role, ''), 'Staff'),
    u.UserName, u.NormalizedUserName,
    u.Email, u.NormalizedEmail, u.EmailConfirmed, u.PasswordHash,
    ISNULL(u.SecurityStamp, LOWER(NEWID())), ISNULL(u.ConcurrencyStamp, LOWER(NEWID())),
    u.PhoneNumber, u.PhoneNumberConfirmed, u.TwoFactorEnabled, u.LockoutEnd, u.LockoutEnabled, u.AccessFailedCount
FROM [$(TenantDb)].dbo.AspNetUsers u
WHERE NOT EXISTS (SELECT 1 FROM dbo.AspNetUsers a WHERE a.NormalizedUserName = u.NormalizedUserName);

-- Preserve TOTP enrolment (the tenant DB stores the secret on the user row).
INSERT INTO dbo.totp_secrets (Id, UserId, SecretKey, IsVerified, LastCounter, CreatedAt, VerifiedAt)
SELECT LOWER(NEWID()), u.Id, u.TotpSecret, 1, u.TotpLastCounter, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM [$(TenantDb)].dbo.AspNetUsers u
WHERE u.TotpEnabled = 1
  AND u.TotpSecret IS NOT NULL AND u.TotpSecret <> ''
  AND NOT EXISTS (SELECT 1 FROM dbo.totp_secrets t WHERE t.UserId = u.Id);

-- Role membership, so role-based checks agree with the copied Role column.
INSERT INTO dbo.AspNetUserRoles (UserId, RoleId)
SELECT u.Id, r.Id
FROM [$(TenantDb)].dbo.AspNetUserRoles ur
JOIN [$(TenantDb)].dbo.AspNetUsers u ON u.Id = ur.UserId
JOIN [$(TenantDb)].dbo.AspNetRoles tr ON tr.Id = ur.RoleId
JOIN dbo.AspNetRoles r ON r.NormalizedName = UPPER(tr.Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.AspNetUserRoles x WHERE x.UserId = u.Id AND x.RoleId = r.Id);

COMMIT;

SELECT 'users', COUNT(*) FROM dbo.AspNetUsers
UNION ALL SELECT 'totp', COUNT(*) FROM dbo.totp_secrets
UNION ALL SELECT 'user_roles', COUNT(*) FROM dbo.AspNetUserRoles;

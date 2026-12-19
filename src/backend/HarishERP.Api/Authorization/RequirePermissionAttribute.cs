using Microsoft.AspNetCore.Authorization;

namespace HarishERP.Api.Authorization;

public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute(permission);

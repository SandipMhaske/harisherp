using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarishERP.Api.Authorization;
using HarishERP.Api.Hubs;
using HarishERP.Api.Services;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Authorize]
[RequireModule("salesman")]
public sealed class SfaController(AppDbContext db, UserManager<ApplicationUser> users, ITenantContext tenants, IHubContext<ErpHub> hub) : ControllerBase
{
    // Permission matrix (no AuthServer claim rollout): Owner/Admin manage; Manager views team; Salesman uses own assignment endpoints.
    // Existing permission claims are honored when present.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool Has(string p) => User.HasClaim("permission", p);
    private bool CanManage => User.IsInRole("Owner") || User.IsInRole("Admin") || Has("sfa.manage") || Has("staff.edit");
    private bool CanViewTeam => CanManage || User.IsInRole("Manager") || Has("sfa.view_team") || Has("reports.view");
    private bool IsSalesman => User.IsInRole("Salesman") || Has("sfa.self") || User.IsInRole("Owner") || User.IsInRole("Admin") || User.IsInRole("Manager");

    private static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000;
        static double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1); var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private async Task<SalesmanAssignment?> MyAssignmentAsync(CancellationToken ct)
    {
        var uid = UserId;
        var user = uid.Length == 0 ? null : await users.FindByIdAsync(uid);
        var q = db.SalesmanAssignments.AsQueryable().Where(x => x.Status == "active");
        if (user?.EmployeeId is Guid empId)
        {
            var byEmp = await q.Where(x => x.EmployeeId == empId).OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct);
            if (byEmp != null) return byEmp;
        }
        // fallback: no mapping => no access
        return null;
    }

    private static SfaConfigDto ToDto(TenantSfaConfiguration c) => new(c.SfaEnabled, c.GpsCheckInRequired, c.GpsCheckOutRequired, c.VisitRadiusMeters, c.AllowOfflineOrders, c.AllowOfflineCollections, c.AllowOfflineCustomerCreate, c.MaxDevicesPerUser, c.AllowedPaymentMethods, c.OrderWorkflow, c.CollectionWorkflow);

    [HttpGet("api/v1/tenant/sfa/config")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<ActionResult<SfaConfigDto>> GetConfig(CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var c = await db.TenantSfaConfigurations.OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (c == null) { c = new TenantSfaConfiguration(); db.TenantSfaConfigurations.Add(c); await db.SaveChangesAsync(ct); }
        return Ok(ToDto(c));
    }

    [HttpPut("api/v1/tenant/sfa/config")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<ActionResult<SfaConfigDto>> SaveConfig([FromBody] SaveSfaConfigRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var c = await db.TenantSfaConfigurations.OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (c == null) { c = new TenantSfaConfiguration(); db.TenantSfaConfigurations.Add(c); }
        c.SfaEnabled = req.SfaEnabled;
        c.GpsCheckInRequired = req.GpsCheckInRequired;
        c.GpsCheckOutRequired = req.GpsCheckOutRequired;
        c.VisitRadiusMeters = Math.Clamp(req.VisitRadiusMeters, 10, 10000);
        c.AllowOfflineOrders = req.AllowOfflineOrders;
        c.AllowOfflineCollections = req.AllowOfflineCollections;
        c.AllowOfflineCustomerCreate = req.AllowOfflineCustomerCreate;
        c.MaxDevicesPerUser = Math.Clamp(req.MaxDevicesPerUser, 1, 20);
        c.AllowedPaymentMethods = string.IsNullOrWhiteSpace(req.AllowedPaymentMethods) ? c.AllowedPaymentMethods : req.AllowedPaymentMethods!;
        c.OrderWorkflow = string.IsNullOrWhiteSpace(req.OrderWorkflow) ? c.OrderWorkflow : req.OrderWorkflow!;
        c.CollectionWorkflow = string.IsNullOrWhiteSpace(req.CollectionWorkflow) ? c.CollectionWorkflow : req.CollectionWorkflow!;
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(c));
    }

    [HttpGet("api/v1/sfa/assignments")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ListAssignments(CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var rows = await (from a in db.SalesmanAssignments
                          join e in db.Employees on a.EmployeeId equals e.Id into ej
                          from e in ej.DefaultIfEmpty()
                          orderby e.Name
                          select new SalesmanAssignmentDto(a.Id, a.EmployeeId, e != null ? e.Name : "", a.SalesmanCode, a.BranchId, a.ReportingManagerEmployeeId, a.WarehouseGodownId, a.Status, a.EffectiveFrom, a.EffectiveTo)).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/assignments")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> SaveAssignment([FromBody] SaveSalesmanAssignmentRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        if (!await db.Employees.AnyAsync(x => x.Id == req.EmployeeId, ct)) return BadRequest(new { error = "Employee not found in this tenant." });
        if (req.BranchId.HasValue && !await db.Branches.AnyAsync(x => x.Id == req.BranchId.Value, ct)) return BadRequest(new { error = "Branch not found." });
        if (req.WarehouseGodownId.HasValue && !await db.Godowns.AnyAsync(x => x.Id == req.WarehouseGodownId.Value, ct)) return BadRequest(new { error = "Warehouse/godown not found." });
        var a = new SalesmanAssignment { EmployeeId = req.EmployeeId, SalesmanCode = req.SalesmanCode?.Trim() ?? "", BranchId = req.BranchId, ReportingManagerEmployeeId = req.ReportingManagerEmployeeId, WarehouseGodownId = req.WarehouseGodownId, Status = string.IsNullOrWhiteSpace(req.Status) ? "active" : req.Status!, EffectiveFrom = (req.EffectiveFrom ?? DateTime.UtcNow).Date, EffectiveTo = req.EffectiveTo?.Date };
        db.SalesmanAssignments.Add(a);
        await db.SaveChangesAsync(ct);
        return Ok(new { a.Id });
    }

    [HttpGet("api/v1/sfa/territories")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ListTerritories(CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var rows = await db.SalesTerritories.OrderBy(x => x.Name).Select(x => new SalesTerritoryDto(x.Id, x.Code, x.Name, x.BranchId, x.State, x.District, x.City, x.Area, x.PinCodes, x.ManagerEmployeeId, x.Active)).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/territories")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> SaveTerritory([FromBody] SaveSalesTerritoryRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required." });
        if (req.BranchId.HasValue && !await db.Branches.AnyAsync(x => x.Id == req.BranchId.Value, ct)) return BadRequest(new { error = "Branch not found." });
        var t = new SalesTerritory { Code = req.Code?.Trim() ?? "", Name = req.Name.Trim(), BranchId = req.BranchId, State = req.State ?? "", District = req.District ?? "", City = req.City ?? "", Area = req.Area ?? "", PinCodes = req.PinCodes ?? "", ManagerEmployeeId = req.ManagerEmployeeId, Active = req.Active };
        db.SalesTerritories.Add(t);
        await db.SaveChangesAsync(ct);
        return Ok(new { t.Id });
    }

    [HttpGet("api/v1/sfa/routes")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ListRoutes(CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var routes = await db.SalesRoutes.Include(x => x.Stops).OrderBy(x => x.Name).ToListAsync(ct);
        var clientIds = routes.SelectMany(r => r.Stops).Select(s => s.ClientId).Distinct().ToList();
        var names = await db.Clients.Where(c => clientIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var rows = routes.Select(r => new SalesRouteDto(r.Id, r.Code, r.Name, r.TerritoryId, r.SalesmanAssignmentId, r.VisitFrequency, r.WorkingDays, r.EffectiveFrom, r.EffectiveTo, r.Active,
            r.Stops.OrderBy(s => s.Sequence).Select(s => new SalesRouteStopDto(s.Id, s.ClientId, names.TryGetValue(s.ClientId, out var n) ? n : "", s.Sequence, s.VisitWindow)).ToList())).ToList();
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/routes")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> SaveRoute([FromBody] SaveSalesRouteRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required." });
        if (req.TerritoryId.HasValue && !await db.SalesTerritories.AnyAsync(x => x.Id == req.TerritoryId.Value, ct)) return BadRequest(new { error = "Territory not found." });
        if (req.SalesmanAssignmentId.HasValue && !await db.SalesmanAssignments.AnyAsync(x => x.Id == req.SalesmanAssignmentId.Value, ct)) return BadRequest(new { error = "Salesman assignment not found." });
        var stopClientIds = (req.Stops ?? []).Select(s => s.ClientId).Distinct().ToList();
        var validClientCount = await db.Clients.CountAsync(c => stopClientIds.Contains(c.Id), ct);
        if (validClientCount != stopClientIds.Count) return BadRequest(new { error = "One or more customers are invalid for this tenant." });
        var r = new SalesRoute { Code = req.Code?.Trim() ?? "", Name = req.Name.Trim(), TerritoryId = req.TerritoryId, SalesmanAssignmentId = req.SalesmanAssignmentId, VisitFrequency = req.VisitFrequency ?? "weekly", WorkingDays = req.WorkingDays ?? "", EffectiveFrom = req.EffectiveFrom?.Date, EffectiveTo = req.EffectiveTo?.Date, Active = req.Active };
        foreach (var s in req.Stops ?? []) r.Stops.Add(new SalesRouteStop { ClientId = s.ClientId, Sequence = s.Sequence, VisitWindow = s.VisitWindow ?? "" });
        db.SalesRoutes.Add(r);
        await db.SaveChangesAsync(ct);
        return Ok(new { r.Id });
    }

    [HttpPost("api/v1/sfa/customer-assignments")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> AssignCustomer([FromBody] SaveCustomerAssignmentRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        if (!await db.SalesmanAssignments.AnyAsync(x => x.Id == req.SalesmanAssignmentId, ct)) return BadRequest(new { error = "Salesman assignment not found." });
        if (!await db.Clients.AnyAsync(x => x.Id == req.ClientId, ct)) return BadRequest(new { error = "Customer not found." });
        if (req.TerritoryId.HasValue && !await db.SalesTerritories.AnyAsync(x => x.Id == req.TerritoryId.Value, ct)) return BadRequest(new { error = "Territory not found." });
        if (req.RouteId.HasValue && !await db.SalesRoutes.AnyAsync(x => x.Id == req.RouteId.Value, ct)) return BadRequest(new { error = "Route not found." });
        var a = new SalesmanCustomerAssignment { SalesmanAssignmentId = req.SalesmanAssignmentId, ClientId = req.ClientId, TerritoryId = req.TerritoryId, RouteId = req.RouteId, EffectiveFrom = (req.EffectiveFrom ?? DateTime.UtcNow).Date, EffectiveTo = req.EffectiveTo?.Date, Active = req.Active };
        db.SalesmanCustomerAssignments.Add(a);
        await db.SaveChangesAsync(ct);
        return Ok(new { a.Id });
    }

    [HttpGet("api/v1/sfa/my/profile")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyProfile(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null) return NotFound(new { error = "No active salesman assignment for this user." });
        var emp = await db.Employees.Where(x => x.Id == a.EmployeeId).Select(x => new { x.Name, x.Phone }).FirstOrDefaultAsync(ct);
        return Ok(new { assignmentId = a.Id, a.EmployeeId, employeeName = emp?.Name ?? ", phone = emp?.Phone ?? ", a.SalesmanCode, a.BranchId, a.WarehouseGodownId, a.Status });
    }

    [HttpGet("api/v1/sfa/my/orders")]
    [Authorize(Roles = "Salesman")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyOrders(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var ids = await db.SalesmanCustomerAssignments.Where(x => x.SalesmanAssignmentId == a.Id && x.Active).Select(x => x.ClientId).Distinct().ToListAsync(ct);
        if (ids.Count == 0) return Ok(Array.Empty<object>());
        var rows = await db.SalesOrders.Where(x => x.ClientId.HasValue && ids.Contains(x.ClientId.Value))
            .OrderByDescending(x => x.OrderDate).Take(100)
            .Select(x => new { x.Id, x.OrderNumber, x.ClientId, clientName = x.ClientNameSnapshot, x.OrderDate, x.Status, x.Total }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("api/v1/sfa/my/customers")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyCustomers([FromQuery] string? q, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var ids = await db.SalesmanCustomerAssignments.Where(x => x.SalesmanAssignmentId == a.Id && x.Active).Select(x => x.ClientId).Distinct().ToListAsync(ct);
        // if no explicit assignments, fall back to all tenant clients only for managers; salesman gets none
        if (ids.Count == 0 && !CanManage) return Ok(Array.Empty<object>());
        var query = db.Clients.AsQueryable();
        if (ids.Count > 0) query = query.Where(c => ids.Contains(c.Id));
        if (!string.IsNullOrWhiteSpace(q)) { var s = q.Trim().ToLower(); query = query.Where(c => c.Name.ToLower().Contains(s) || c.Phone.Contains(s)); }
        var rows = await query.OrderBy(c => c.Name).Take(200).Select(c => new { c.Id, c.Name, c.Phone, c.Address, c.City, c.State, c.Gstin, c.Route, c.Group, c.Latitude, c.Longitude, c.CreditLimit }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/devices/register")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> RegisterDevice([FromBody] RegisterDeviceRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.DeviceId)) return BadRequest(new { error = "DeviceId required." });
        var uid = UserId;
        var existing = await db.SalesmanDevices.FirstOrDefaultAsync(x => x.DeviceId == req.DeviceId && x.UserId == uid, ct);
        if (existing != null)
        {
            if (existing.Revoked) return StatusCode(403, new { error = "This device is revoked for this user." });
            existing.DeviceName = req.DeviceName ?? existing.DeviceName;
            existing.LastSyncAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Ok(new { existing.Id, existing.DeviceId, existing.Revoked });
        }
        var cfg = await db.TenantSfaConfigurations.OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? new TenantSfaConfiguration();
        var activeCount = await db.SalesmanDevices.CountAsync(x => x.UserId == uid && !x.Revoked, ct);
        if (activeCount >= Math.Max(1, cfg.MaxDevicesPerUser)) return BadRequest(new { error = $"Device limit reached ({cfg.MaxDevicesPerUser}). Revoke an old device first." });
        var a = await MyAssignmentAsync(ct);
        var d = new SalesmanDevice { SalesmanAssignmentId = a?.Id, UserId = uid, DeviceId = req.DeviceId.Trim(), DeviceName = (req.DeviceName ?? "").Trim(), LastSyncAt = DateTime.UtcNow };
        db.SalesmanDevices.Add(d);
        await db.SaveChangesAsync(ct);
        return Ok(new { d.Id, d.DeviceId, d.Revoked });
    }

    [HttpGet("api/v1/sfa/devices")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> Devices(CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var rows = await db.SalesmanDevices.OrderByDescending(x => x.LastSyncAt ?? x.RegisteredAt).Take(500)
            .Select(x => new { x.Id, x.SalesmanAssignmentId, x.UserId, x.DeviceId, x.DeviceName, x.RegisteredAt, x.LastSyncAt, x.Revoked }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/devices/{id:guid}/revoke")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> RevokeDevice(Guid id, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var d = await db.SalesmanDevices.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d == null) return NotFound();
        d.Revoked = true;
        await db.SaveChangesAsync(ct);
        return Ok(new { d.Id, d.Revoked });
    }
    [HttpGet("api/v1/sfa/my/dashboard")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyDashboard(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var today = DateTime.UtcNow.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var nextMonth = monthStart.AddMonths(1);
        var assignedClientIds = await db.SalesmanCustomerAssignments.Where(x => x.SalesmanAssignmentId == a.Id && x.Active).Select(x => x.ClientId).Distinct().ToListAsync(ct);
        var assignedCustomers = assignedClientIds.Count;
        var visitsTodayQ = db.CustomerVisits.Where(x => x.SalesmanAssignmentId == a.Id && x.PlannedAt >= today && x.PlannedAt < today.AddDays(1));
        var visitsToday = await visitsTodayQ.CountAsync(ct);
        var visitsDone = await visitsTodayQ.CountAsync(x => x.Status == "completed" || x.CheckedOutAt != null, ct);

        // Scope money metrics to assigned customers only (no tenant-wide leak).
        var openOrders = await db.SalesOrders.CountAsync(x => (x.Status == "open" || x.Status == "confirmed") && x.ClientId.HasValue && assignedClientIds.Contains(x.ClientId.Value), ct);
        var monthSales = await db.Invoices.Where(x => !x.IsTrashed && x.InvoiceDate >= monthStart && x.InvoiceDate < nextMonth && x.ClientId.HasValue && assignedClientIds.Contains(x.ClientId.Value)).SumAsync(x => (decimal?)x.Total, ct) ?? 0;
        var monthCollections = await db.Receipts.Where(x => x.Date >= monthStart && x.Date < nextMonth && x.InvoiceId != null && db.Invoices.Any(i => i.Id == x.InvoiceId && i.ClientId.HasValue && assignedClientIds.Contains(i.ClientId.Value))).SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        var outstanding = await db.Invoices.Where(x => !x.IsTrashed && x.ClientId.HasValue && assignedClientIds.Contains(x.ClientId.Value)).SumAsync(x => (decimal?)(x.Total - x.PaidAmount), ct) ?? 0;
        return Ok(new SfaDashboardDto(assignedCustomers, visitsToday, visitsDone, openOrders, monthSales, monthCollections, outstanding));
    }

    [HttpPost("api/v1/sfa/visits/plan")]
    [Authorize(Roles = "Owner,Admin,Manager,Salesman")]
    public async Task<IActionResult> PlanVisit([FromBody] PlanVisitRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        if (!await CanAccessClient(a, req.ClientId, ct)) return Forbid();
        var v = new CustomerVisit { SalesmanAssignmentId = a.Id, ClientId = req.ClientId, RouteId = req.RouteId, PlannedAt = req.PlannedAt == default ? DateTime.UtcNow : req.PlannedAt, Status = "planned", Notes = req.Notes ?? "" };
        db.CustomerVisits.Add(v);
        await db.SaveChangesAsync(ct);
        return Ok(new { v.Id });
    }

    [HttpPost("api/v1/sfa/visits/check-in")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CheckIn([FromBody] CheckInRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var cfg = await db.TenantSfaConfigurations.OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? new TenantSfaConfiguration();
        if (cfg.GpsCheckInRequired && (string.IsNullOrWhiteSpace(req.Lat) || string.IsNullOrWhiteSpace(req.Lng))) return BadRequest(new { error = "GPS location required for check-in." });
        var v = await db.CustomerVisits.FirstOrDefaultAsync(x => x.Id == req.VisitId && x.SalesmanAssignmentId == a.Id, ct);
        if (v == null) return NotFound();
        if (v.CheckedInAt != null) return Ok(new { v.Id, status = v.Status, already = true });
        if (cfg.VisitRadiusMeters > 0 && double.TryParse(req.Lat, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lat) && double.TryParse(req.Lng, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lng))
        {
            var cust = await db.Clients.Where(x => x.Id == v.ClientId).Select(x => new { x.Latitude, x.Longitude }).FirstOrDefaultAsync(ct);
            if (cust?.Latitude != null && cust?.Longitude != null)
            {
                var dist = DistanceMeters(lat, lng, cust.Latitude.Value, cust.Longitude.Value);
                if (dist > cfg.VisitRadiusMeters) return BadRequest(new { error = $"Check-in is outside allowed radius ({cfg.VisitRadiusMeters}m)." });
            }
        }
        v.CheckedInAt = DateTime.UtcNow;
        v.CheckInLat = req.Lat ?? ""; v.CheckInLng = req.Lng ?? "";
        v.Status = "checked-in";
        await db.SaveChangesAsync(ct);
        return Ok(new { v.Id, status = v.Status });
    }

    [HttpPost("api/v1/sfa/visits/check-out")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CheckOut([FromBody] CheckOutRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var cfg = await db.TenantSfaConfigurations.OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? new TenantSfaConfiguration();
        if (cfg.GpsCheckOutRequired && (string.IsNullOrWhiteSpace(req.Lat) || string.IsNullOrWhiteSpace(req.Lng))) return BadRequest(new { error = "GPS location required for check-out." });
        var v = await db.CustomerVisits.FirstOrDefaultAsync(x => x.Id == req.VisitId && x.SalesmanAssignmentId == a.Id, ct);
        if (v == null) return NotFound();
        if (cfg.VisitRadiusMeters > 0 && double.TryParse(req.Lat, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lat) && double.TryParse(req.Lng, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lng))
        {
            var cust = await db.Clients.Where(x => x.Id == v.ClientId).Select(x => new { x.Latitude, x.Longitude }).FirstOrDefaultAsync(ct);
            if (cust?.Latitude != null && cust?.Longitude != null)
            {
                var dist = DistanceMeters(lat, lng, cust.Latitude.Value, cust.Longitude.Value);
                if (dist > cfg.VisitRadiusMeters) return BadRequest(new { error = $"Check-out is outside allowed radius ({cfg.VisitRadiusMeters}m)." });
            }
        }
        v.CheckedOutAt = DateTime.UtcNow;
        v.CheckOutLat = req.Lat ?? ""; v.CheckOutLng = req.Lng ?? "";
        v.Outcome = req.Outcome ?? v.Outcome;
        v.Notes = req.Notes ?? v.Notes;
        v.Status = "completed";
        await db.SaveChangesAsync(ct);
        return Ok(new { v.Id, status = v.Status });
    }

    [HttpGet("api/v1/sfa/my/visits")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyVisits([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct = default)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var start = (from ?? DateTime.UtcNow.Date).Date;
        var end = (to ?? start.AddDays(1)).Date;
        var rows = await (from v in db.CustomerVisits
                          join c in db.Clients on v.ClientId equals c.Id into cj
                          from c in cj.DefaultIfEmpty()
                          where v.SalesmanAssignmentId == a.Id && v.PlannedAt >= start && v.PlannedAt < end.AddDays(1)
                          orderby v.PlannedAt
                          select new VisitDto(v.Id, v.SalesmanAssignmentId, v.ClientId, c != null ? c.Name : "", v.RouteId, v.PlannedAt, v.CheckedInAt, v.CheckedOutAt, v.Status, v.Outcome, v.Notes)).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/leads")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CreateLead([FromBody] SaveSalesLeadRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null && !CanManage) return Forbid();
        if (string.IsNullOrWhiteSpace(req.BusinessName)) return BadRequest(new { error = "Business name required." });
        var lead = new SalesLead { SalesmanAssignmentId = a?.Id, BusinessName = req.BusinessName.Trim(), ContactName = req.ContactName ?? "", Phone = req.Phone ?? "", Email = req.Email ?? "", Gstin = (req.Gstin ?? "").Trim().ToUpperInvariant(), Address = req.Address ?? "", City = req.City ?? "", State = req.State ?? "", Pin = req.Pin ?? "", Status = "submitted" };
        db.SalesLeads.Add(lead);
        await db.SaveChangesAsync(ct);
        return Ok(new { lead.Id, lead.Status });
    }

    [HttpGet("api/v1/sfa/leads")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ListLeads([FromQuery] string? status, CancellationToken ct)
    {
        if (!CanManage) { var a = await MyAssignmentAsync(ct); if (a == null || !IsSalesman) return Forbid(); var mine = await db.SalesLeads.Where(x => x.SalesmanAssignmentId == a.Id).OrderByDescending(x => x.CreatedAtUtc).Select(x => ToLeadDto(x)).ToListAsync(ct); return Ok(mine); }
        var q = db.SalesLeads.AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        return Ok(await q.OrderByDescending(x => x.CreatedAtUtc).Select(x => ToLeadDto(x)).ToListAsync(ct));
    }

    [HttpPost("api/v1/sfa/leads/{id:guid}/approve")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ApproveLead(Guid id, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var lead = await db.SalesLeads.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (lead == null) return NotFound();
        if (lead.Status == "approved") return Ok(new { lead.Id, lead.Status, lead.ApprovedClientId });
        var client = new Client { Name = lead.BusinessName, Address = lead.Address, City = lead.City, Pin = lead.Pin, State = lead.State, Gstin = lead.Gstin, Email = lead.Email, Phone = lead.Phone };
        db.Clients.Add(client);
        lead.Status = "approved"; lead.ApprovedClientId = client.Id;
        await db.SaveChangesAsync(ct);
        return Ok(new { lead.Id, lead.Status, lead.ApprovedClientId });
    }

    [HttpPost("api/v1/sfa/leads/{id:guid}/reject")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> RejectLead(Guid id, [FromBody] LeadDecisionRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var lead = await db.SalesLeads.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (lead == null) return NotFound();
        lead.Status = "rejected"; lead.RejectionReason = req.Reason ?? "";
        await db.SaveChangesAsync(ct);
        return Ok(new { lead.Id, lead.Status });
    }

    [HttpPost("api/v1/sfa/sync/push")]
    [Authorize(Roles = "Salesman")]
    public async Task<ActionResult<List<SyncPushResultDto>>> SyncPush([FromBody] SyncPushRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null && !CanManage) return Forbid();
        var deviceId = (req.DeviceId ?? req.Operations?.FirstOrDefault()?.DeviceId ?? "").Trim();
        if (deviceId.Length > 0)
        {
            var dev = await db.SalesmanDevices.FirstOrDefaultAsync(x => x.DeviceId == deviceId && x.UserId == UserId, ct);
            if (dev != null && dev.Revoked) return StatusCode(403, new { error = "Device is revoked." });
            if (dev != null) { dev.LastSyncAt = DateTime.UtcNow; await db.SaveChangesAsync(ct); }
        }
        var results = new List<SyncPushResultDto>();
        foreach (var op in req.Operations ?? [])
        {
            if (string.IsNullOrWhiteSpace(op.OperationId) || string.IsNullOrWhiteSpace(op.DeviceId))
            { results.Add(new(op.OperationId ?? "", "failed", "OperationId and DeviceId required.", null)); continue; }
            var existing = await db.MobileSyncOperations.FirstOrDefaultAsync(x => x.OperationId == op.OperationId, ct);
            if (existing != null) { results.Add(new(op.OperationId, "duplicate", null, existing.EntityId)); continue; }
            var (status, err, serverId) = await ApplySyncOp(a, op, ct);
            db.MobileSyncOperations.Add(new MobileSyncOperation { OperationId = op.OperationId, DeviceId = op.DeviceId, UserId = UserId, EntityType = op.EntityType ?? "", EntityId = serverId ?? op.EntityId ?? "", OperationType = op.OperationType ?? "", ClientTimestamp = op.ClientTimestamp, PayloadJson = op.Payload.GetRawText(), Status = status, Error = err ?? "" });
            await db.SaveChangesAsync(ct);
            results.Add(new(op.OperationId, status, err, serverId));
        }
        return Ok(results);
    }

    [HttpGet("api/v1/sfa/sync/status")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> SyncStatus([FromQuery] string deviceId, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null && !CanManage) return Forbid();
        var last = await db.MobileSyncOperations.Where(x => x.DeviceId == deviceId).OrderByDescending(x => x.CreatedAtUtc).Select(x => new { x.OperationId, x.Status, x.CreatedAtUtc }).FirstOrDefaultAsync(ct);
        return Ok(new { deviceId, last });
    }

    private async Task<bool> CanAccessClient(SalesmanAssignment a, Guid clientId, CancellationToken ct)
    {
        if (!await db.Clients.AnyAsync(x => x.Id == clientId, ct)) return false; // tenant-filtered
        var assigned = await db.SalesmanCustomerAssignments.AnyAsync(x => x.SalesmanAssignmentId == a.Id && x.ClientId == clientId && x.Active, ct);
        if (assigned) return true;
        return false;
    }

    private async Task<(string status, string? error, string? serverId)> ApplySyncOp(SalesmanAssignment? a, SyncOperationDto op, CancellationToken ct)
    {
        try
        {
            if (a == null) return ("failed", "No salesman assignment.", null);
            var type = (op.EntityType ?? "").ToLowerInvariant();
            if (type == "visit-checkin")
            {
                if (!Guid.TryParse(op.EntityId, out var vid)) return ("failed", "Invalid visit id.", null);
                var v = await db.CustomerVisits.FirstOrDefaultAsync(x => x.Id == vid && x.SalesmanAssignmentId == a.Id, ct);
                if (v == null) return ("failed", "Visit not found.", null);
                if (v.CheckedInAt == null) { v.CheckedInAt = DateTime.UtcNow; v.Status = "checked-in"; }
                return ("applied", null, v.Id.ToString());
            }
            if (type == "visit-checkout")
            {
                if (!Guid.TryParse(op.EntityId, out var vid)) return ("failed", "Invalid visit id.", null);
                var v = await db.CustomerVisits.FirstOrDefaultAsync(x => x.Id == vid && x.SalesmanAssignmentId == a.Id, ct);
                if (v == null) return ("failed", "Visit not found.", null);
                v.CheckedOutAt ??= DateTime.UtcNow; v.Status = "completed";
                return ("applied", null, v.Id.ToString());
            }
            if (type == "lead")
            {
                var payload = op.Payload.Deserialize<SaveSalesLeadRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload == null || string.IsNullOrWhiteSpace(payload.BusinessName)) return ("failed", "Invalid lead payload.", null);
                var lead = new SalesLead { SalesmanAssignmentId = a.Id, BusinessName = payload.BusinessName.Trim(), ContactName = payload.ContactName ?? "", Phone = payload.Phone ?? "", Email = payload.Email ?? "", Gstin = (payload.Gstin ?? "").Trim().ToUpperInvariant(), Address = payload.Address ?? "", City = payload.City ?? "", State = payload.State ?? "", Pin = payload.Pin ?? "", Status = "submitted" };
                db.SalesLeads.Add(lead);
                await db.SaveChangesAsync(ct);
                return ("applied", null, lead.Id.ToString());
            }
            if (type == "collection")
            {
                var payload = op.Payload.Deserialize<SfaCollectionRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload == null) return ("failed", "Invalid collection payload.", null);
                if (!await CanAccessClient(a, payload.ClientId, ct)) return ("failed", "Customer not assigned.", null);
                var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == payload.ClientId, ct);
                if (client == null) return ("failed", "Customer not found.", null);
                var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((tenants.TenantKey ?? "") + "\u001f" + UserId + "\u001f" + op.OperationId)));
                var replay = await db.ReceiptCommands.AsNoTracking().SingleOrDefaultAsync(c => c.KeyHash == keyHash, ct);
                if (replay != null) return ("duplicate", null, null);
                var r = new Receipt { Date = payload.Date ?? DateTime.UtcNow.Date, ReceiptNo = "RCPT-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), ClientName = client.Name, ClientAddress = client.Address, Amount = payload.Amount, PaymentMode = (payload.PaymentMode ?? "cash").ToLowerInvariant(), ReferenceNo = payload.ReferenceNo ?? "", InvoiceId = payload.InvoiceId, Note = payload.Note ?? "", Source = "sfa-sync" };
                if (r.InvoiceId.HasValue)
                {
                    var inv = await db.Invoices.FirstOrDefaultAsync(i => i.Id == r.InvoiceId.Value, ct);
                    if (inv == null || inv.ClientId != payload.ClientId) return ("failed", "Invoice not found for this customer.", null);
                    var newPaid = inv.PaidAmount + r.Amount; inv.PaidAmount = newPaid; inv.PaymentStatus = newPaid >= inv.Total ? "paid" : (newPaid > 0 ? "partial" : "unpaid"); inv.UpdatedAtUtc = DateTime.UtcNow;
                    db.InvoicePayments.Add(new InvoicePayment { InvoiceId = inv.Id, Amount = r.Amount, PaymentMode = r.PaymentMode, ReferenceNumber = r.ReferenceNo, Notes = r.Note, PaymentDate = r.Date });
                    r.BillId = inv.InvoiceNumber; r.AgainstInvoice = inv.InvoiceNumber;
                }
                db.Receipts.Add(r);
                db.ReceiptCommands.Add(new ReceiptCommand { KeyHash = keyHash, ResultJson = JsonSerializer.Serialize(new { r.Id, r.ReceiptNo, op.OperationId }) });
                await JournalPosting.PostOrReplace(db, JournalPosting.BuildReceipt(r), ct);
                await db.SaveChangesAsync(ct);
                return ("applied", null, r.Id.ToString());
            }
            if (type == "order")
            {
                var payload = op.Payload.Deserialize<SfaCreateOrderRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload == null) return ("failed", "Invalid order payload.", null);
                if (!await CanAccessClient(a, payload.ClientId, ct)) return ("failed", "Customer not assigned.", null);
                var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == payload.ClientId, ct);
                if (client == null) return ("failed", "Customer not found.", null);
                var items = (payload.Items ?? []).Where(i => i.Quantity > 0).ToList();
                if (items.Count == 0) return ("failed", "No items.", null);
                var productIds = items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
                var products = await db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
                var cfg = await db.TenantSfaConfigurations.OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
                var status = string.Equals(cfg?.OrderWorkflow, "approval", StringComparison.OrdinalIgnoreCase) ? "pending-approval" : "open";
                var o = new SalesOrder { OrderNumber = $"SO-{DateTime.UtcNow:yyyyMMddHHmmssfff}", ClientId = client.Id, ClientNameSnapshot = client.Name, OrderDate = DateTime.UtcNow.Date, Status = status, Note = payload.Note ?? "" };
                foreach (var it in items)
                {
                    if (!it.ProductId.HasValue || !products.TryGetValue(it.ProductId.Value, out var p)) return ("failed", "Product invalid.", null);
                    if (p.Stock < it.Quantity) return ("failed", $"Insufficient stock for {p.Name}.", null);
                    var disc = Math.Clamp(it.DiscountPercent ?? 0m, 0m, 100m);
                    var lineTotal = Math.Round(it.Quantity * p.Rate * (1 - (disc / 100m)) * (1 + (p.TaxPercent / 100m)), 2);
                    o.Items.Add(new SalesOrderItem { ProductId = p.Id, ProductNameSnapshot = p.Name, Quantity = it.Quantity, Rate = p.Rate, TaxPercent = p.TaxPercent, LineTotal = lineTotal });
                    o.Total += lineTotal;
                }
                o.Total = Math.Round(o.Total, 2);
                if (client.CreditLimit.HasValue && client.CreditLimit.Value >= 0)
                {
                    var outstanding = await db.Invoices.Where(x => !x.IsTrashed && x.ClientId == client.Id).SumAsync(x => (decimal?)(x.Total - x.PaidAmount), ct) ?? 0;
                    if (outstanding + o.Total > client.CreditLimit.Value)
                    {
                        if (string.Equals(cfg?.OrderWorkflow, "approval", StringComparison.OrdinalIgnoreCase))
                            o.Status = "pending-credit-approval";
                        else
                            return ("failed", "Credit limit exceeded.", null);
                    }
                }
                db.SalesOrders.Add(o);
                await db.SaveChangesAsync(ct);
                return ("applied", null, o.Id.ToString());
            }
            if (type == "attendance-start")
            {
                var day = DateTime.UtcNow.Date;
                var existing = await db.SalesmanAttendancePunches.FirstOrDefaultAsync(x => x.SalesmanAssignmentId == a.Id && x.Day == day, ct);
                if (existing != null && existing.StartAt != null) return ("duplicate", null, existing.Id.ToString());
                var p = existing ?? new SalesmanAttendancePunch { SalesmanAssignmentId = a.Id, Day = day };
                p.StartAt = DateTime.UtcNow; if (existing == null) db.SalesmanAttendancePunches.Add(p);
                await db.SaveChangesAsync(ct);
                return ("applied", null, p.Id.ToString());
            }
            if (type == "attendance-end")
            {
                var day = DateTime.UtcNow.Date;
                var p = await db.SalesmanAttendancePunches.FirstOrDefaultAsync(x => x.SalesmanAssignmentId == a.Id && x.Day == day, ct);
                if (p == null) return ("failed", "Start day first.", null);
                p.EndAt = DateTime.UtcNow; await db.SaveChangesAsync(ct);
                return ("applied", null, p.Id.ToString());
            }
            if (type == "expense")
            {
                var payload = op.Payload.Deserialize<SfaExpenseRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload == null || payload.Amount <= 0) return ("failed", "Invalid expense.", null);
                var emp = await db.Employees.Where(x => x.Id == a.EmployeeId).Select(x => x.Name).FirstOrDefaultAsync(ct);
                db.Expenses.Add(new Expense { Date = payload.Date ?? DateTime.UtcNow.Date, Description = payload.Description ?? "", Category = payload.Category ?? "Field", Amount = payload.Amount, PaymentMode = payload.PaymentMode ?? "Cash", Note = $"[sfa:{a.Id}] {(payload.Note ?? "").Trim()} {(emp ?? "").Trim()}".Trim() });
                await db.SaveChangesAsync(ct);
                return ("applied", null, op.OperationId);
            }
            if (type == "issue")
            {
                var payload = op.Payload.Deserialize<SfaIssueRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload == null || string.IsNullOrWhiteSpace(payload.Subject)) return ("failed", "Invalid issue.", null);
                if (payload.ClientId.HasValue && !await CanAccessClient(a, payload.ClientId.Value, ct)) return ("failed", "Customer not assigned.", null);
                db.SalesIssues.Add(new SalesIssue { SalesmanAssignmentId = a.Id, ClientId = payload.ClientId, Type = payload.Type ?? "complaint", Subject = payload.Subject.Trim(), Details = payload.Details ?? "", Status = "open" });
                await db.SaveChangesAsync(ct);
                return ("applied", null, op.OperationId);
            }
            if (type == "return")
            {
                var payload = op.Payload.Deserialize<CreateReturnOrderRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload?.ClientId == null || !await CanAccessClient(a, payload.ClientId.Value, ct)) return ("failed", "Customer not assigned.", null);
                var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == payload.ClientId.Value, ct);
                if (client == null) return ("failed", "Customer not found.", null);
                var r = new ReturnOrder { ReturnNumber = payload.ReturnNumber ?? $"RET-{DateTime.UtcNow:yyyyMMddHHmmss}", ClientId = client.Id, ClientNameSnapshot = client.Name, ReturnDate = payload.ReturnDate ?? DateTime.UtcNow.Date, Reason = payload.Reason ?? "" };
                foreach (var it in (payload.Items ?? []).Where(i => i.Quantity > 0)) { r.Items.Add(new ReturnOrderItem { ProductId = it.ProductId, ProductNameSnapshot = it.ProductName ?? "Item", Quantity = it.Quantity, Rate = it.Rate, TaxPercent = it.TaxPercent, LineTotal = Math.Round(it.Quantity * it.Rate, 2) }); r.Total += Math.Round(it.Quantity * it.Rate, 2); }
                db.ReturnOrders.Add(r); await db.SaveChangesAsync(ct);
                return ("applied", null, r.Id.ToString());
            }
            return ("failed", $"Unsupported entityType '{op.EntityType}'.", null);
        }
        catch (Exception ex)
        {
            return ("failed", ex.Message, null);
        }
    }

    [HttpGet("api/v1/sfa/my/outstanding")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyOutstanding(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var ids = await db.SalesmanCustomerAssignments.Where(x => x.SalesmanAssignmentId == a.Id && x.Active).Select(x => x.ClientId).Distinct().ToListAsync(ct);
        if (ids.Count == 0) return Ok(Array.Empty<object>());
        var rows = await db.Invoices
            .Where(x => !x.IsTrashed && x.ClientId.HasValue && ids.Contains(x.ClientId.Value) && x.Total > x.PaidAmount)
            .OrderBy(x => x.DueDate ?? x.InvoiceDate).ThenBy(x => x.InvoiceDate)
            .Take(200)
            .Select(x => new SfaOutstandingInvoiceDto(x.Id, x.InvoiceNumber, x.ClientId, x.ClientNameSnapshot, x.InvoiceDate, x.DueDate, x.Total, x.PaidAmount, x.Total - x.PaidAmount, x.PaymentStatus))
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/collections")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CreateCollection([FromBody] SfaCollectionRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        if (req.Amount <= 0) return BadRequest(new { error = "Enter an amount greater than 0" });
        if (!await CanAccessClient(a, req.ClientId, ct)) return Forbid();
        var key = Request.Headers["Idempotency-Key"].ToString().Trim();
        if (key.Length == 0) key = "sfa-collection-" + Guid.NewGuid().ToString("N");
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((tenants.TenantKey ?? "") + "\u001f" + UserId + "\u001f" + key)));
        var replay = await db.ReceiptCommands.AsNoTracking().SingleOrDefaultAsync(c => c.KeyHash == keyHash, ct);
        if (replay is not null) return Ok(JsonSerializer.Deserialize<object>(replay.ResultJson));

        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == req.ClientId, ct);
        if (client == null) return BadRequest(new { error = "Customer not found." });
        var mode = (req.PaymentMode ?? "cash").ToLowerInvariant();
        var r = new Receipt
        {
            Date = req.Date ?? DateTime.UtcNow.Date,
            ReceiptNo = "RCPT-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            ClientName = client.Name,
            ClientAddress = client.Address,
            Amount = req.Amount,
            PaymentMode = mode,
            ReferenceNo = req.ReferenceNo ?? "",
            InvoiceId = req.InvoiceId,
            Note = req.Note ?? "",
            Source = "sfa"
        };

        Invoice? inv = null;
        if (r.InvoiceId.HasValue)
        {
            inv = await db.Invoices.FirstOrDefaultAsync(i => i.Id == r.InvoiceId.Value, ct);
            if (inv == null || inv.ClientId != req.ClientId) return BadRequest(new { error = "Invoice not found for this customer." });
        }
        if (inv is not null && r.Amount > 0)
        {
            var newPaid = inv.PaidAmount + r.Amount;
            inv.PaidAmount = newPaid;
            inv.PaymentStatus = newPaid >= inv.Total ? "paid" : (newPaid > 0 ? "partial" : "unpaid");
            inv.UpdatedAtUtc = DateTime.UtcNow;
            db.InvoicePayments.Add(new InvoicePayment { InvoiceId = inv.Id, Amount = r.Amount, PaymentMode = r.PaymentMode, ReferenceNumber = r.ReferenceNo, Notes = r.Note, PaymentDate = r.Date });
            r.BillId = inv.InvoiceNumber;
            r.AgainstInvoice = inv.InvoiceNumber;
        }

        db.Receipts.Add(r);
        var dto = new { r.Id, r.Date, r.ReceiptNo, r.ClientName, r.Amount, r.PaymentMode, r.ReferenceNo, r.AgainstInvoice, r.InvoiceId, r.Note, r.Source };
        db.ReceiptCommands.Add(new ReceiptCommand { KeyHash = keyHash, ResultJson = JsonSerializer.Serialize(dto) });
        await JournalPosting.PostOrReplace(db, JournalPosting.BuildReceipt(r), ct);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            replay = await db.ReceiptCommands.AsNoTracking().SingleOrDefaultAsync(c => c.KeyHash == keyHash, ct);
            if (replay is not null) return Ok(JsonSerializer.Deserialize<object>(replay.ResultJson));
            throw;
        }
        await hub.Clients.Group(ErpHub.DeskGroup(tenants.TenantKey)).SendAsync("receiptCreated", new { r.Id, r.Amount }, ct);
        return Ok(dto);
    }

    [HttpGet("api/v1/sfa/my/products")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyProducts([FromQuery] string? q, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var query = db.Products.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) { var s = q.Trim().ToLower(); query = query.Where(p => p.Name.ToLower().Contains(s) || p.Hsn.Contains(s)); }
        var rows = await query.OrderBy(p => p.Name).Take(200)
            .Select(p => new { p.Id, p.Name, p.Hsn, p.Rate, p.TaxPercent, p.Unit, p.Stock })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/orders")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CreateOrder([FromBody] SfaCreateOrderRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        if (!await CanAccessClient(a, req.ClientId, ct)) return Forbid();
        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == req.ClientId, ct);
        if (client == null) return BadRequest(new { error = "Customer not found." });
        var items = (req.Items ?? []).Where(i => i.Quantity > 0).ToList();
        if (items.Count == 0) return BadRequest(new { error = "Add at least one item." });

        var productIds = items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var cfg = await db.TenantSfaConfigurations.OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        var status = string.Equals(cfg?.OrderWorkflow, "approval", StringComparison.OrdinalIgnoreCase) ? "pending-approval" : "open";
        var o = new SalesOrder
        {
            OrderNumber = $"SO-{DateTime.UtcNow:yyyyMMddHHmmssfff}",
            ClientId = client.Id,
            ClientNameSnapshot = client.Name,
            OrderDate = DateTime.UtcNow.Date,
            Status = status,
            Note = req.Note ?? ""
        };
        foreach (var it in items)
        {
            Product? p = null;
            if (it.ProductId.HasValue) { if (!products.TryGetValue(it.ProductId.Value, out p)) return BadRequest(new { error = "One or more products are invalid." }); }
            var name = !string.IsNullOrWhiteSpace(it.ProductName) ? it.ProductName!.Trim() : (p?.Name ?? "");
            if (string.IsNullOrWhiteSpace(name)) return BadRequest(new { error = "Product name required." });
            if (it.Quantity <= 0) return BadRequest(new { error = "Quantity must be greater than 0." });
            var rate = p?.Rate ?? it.Rate; // server-authoritative when product known
            if (rate < 0) return BadRequest(new { error = "Invalid rate." });
            var tax = p?.TaxPercent ?? it.TaxPercent;
            var disc = Math.Clamp(it.DiscountPercent ?? 0m, 0m, 100m);
            if (p != null && p.Stock < it.Quantity) return BadRequest(new { error = $"Insufficient stock for {p.Name}." });
            var lineTotal = Math.Round(it.Quantity * rate * (1 - (disc / 100m)) * (1 + (tax / 100m)), 2);
            o.Items.Add(new SalesOrderItem { ProductId = p?.Id, ProductNameSnapshot = name, Quantity = it.Quantity, Rate = rate, TaxPercent = tax, LineTotal = lineTotal });
            o.Total += lineTotal;
        }
        o.Total = Math.Round(o.Total, 2);
        if (client.CreditLimit.HasValue && client.CreditLimit.Value >= 0)
        {
            var outstanding = await db.Invoices.Where(x => !x.IsTrashed && x.ClientId == client.Id).SumAsync(x => (decimal?)(x.Total - x.PaidAmount), ct) ?? 0;
            if (outstanding + o.Total > client.CreditLimit.Value)
            {
                if (string.Equals(cfg?.OrderWorkflow, "approval", StringComparison.OrdinalIgnoreCase))
                    o.Status = "pending-credit-approval";
                else
                    return BadRequest(new { error = "Credit limit exceeded for this customer." });
            }
        }
        db.SalesOrders.Add(o);
        await db.SaveChangesAsync(ct);
        return Ok(new { o.Id, o.OrderNumber, o.ClientId, clientName = o.ClientNameSnapshot, o.OrderDate, o.Status, o.Total });
    }

    [HttpPost("api/v1/sfa/orders/{id:guid}/approve")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ApproveOrder(Guid id, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var o = await db.SalesOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (o == null) return NotFound();
        if (o.Status is "converted" or "cancelled") return BadRequest(new { error = $"Order cannot be approved from status {o.Status}." });
        o.Status = "open";
        await db.SaveChangesAsync(ct);
        return Ok(new { o.Id, o.Status });
    }

    [HttpPost("api/v1/sfa/orders/{id:guid}/reject")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> RejectOrder(Guid id, [FromBody] LeadDecisionRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var o = await db.SalesOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (o == null) return NotFound();
        if (o.Status == "converted") return BadRequest(new { error = "Converted order cannot be rejected." });
        o.Status = "rejected";
        o.Note = string.IsNullOrWhiteSpace(req.Reason) ? o.Note : (o.Note + " | Rejected: " + req.Reason).Trim();
        await db.SaveChangesAsync(ct);
        return Ok(new { o.Id, o.Status });
    }

    [HttpGet("api/v1/sfa/manager/summary")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ManagerSummary(CancellationToken ct)
    {
        if (!CanViewTeam) return Forbid();
        var start = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var assignments = await (from a in db.SalesmanAssignments.Where(x => x.Status == "active")
                                 join e in db.Employees on a.EmployeeId equals e.Id into ej
                                 from e in ej.DefaultIfEmpty()
                                 select new { a.Id, Name = e != null ? e.Name : a.SalesmanCode }).ToListAsync(ct);
        var rows = new List<object>();
        foreach (var a in assignments)
        {
            var ids = await db.SalesmanCustomerAssignments.Where(x => x.SalesmanAssignmentId == a.Id && x.Active).Select(x => x.ClientId).Distinct().ToListAsync(ct);
            var visitsToday = await db.CustomerVisits.CountAsync(x => x.SalesmanAssignmentId == a.Id && x.PlannedAt.Date == DateTime.UtcNow.Date, ct);
            var visitsDone = await db.CustomerVisits.CountAsync(x => x.SalesmanAssignmentId == a.Id && x.PlannedAt.Date == DateTime.UtcNow.Date && (x.Status == "completed" || x.CheckedOutAt != null), ct);
            var monthSales = ids.Count == 0 ? 0 : await db.SalesOrders.Where(x => x.ClientId.HasValue && ids.Contains(x.ClientId.Value) && x.OrderDate >= start && x.Status != "cancelled" && x.Status != "rejected").SumAsync(x => (decimal?)x.Total, ct) ?? 0;
            var monthCollections = ids.Count == 0 ? 0 : await db.Receipts.Where(x => x.Date >= start && ids.Contains(db.Invoices.Where(i => i.Id == x.InvoiceId).Select(i => i.ClientId).FirstOrDefault() ?? Guid.Empty)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
            var outstanding = ids.Count == 0 ? 0 : await db.Invoices.Where(x => !x.IsTrashed && x.ClientId.HasValue && ids.Contains(x.ClientId.Value)).SumAsync(x => (decimal?)(x.Total - x.PaidAmount), ct) ?? 0;
            rows.Add(new SfaManagerSummaryDto(a.Id, a.Name, ids.Count, visitsToday, visitsDone, monthSales, monthCollections, outstanding));
        }
        return Ok(rows);
    }
    [HttpGet("api/v1/sfa/my/expenses")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyExpenses(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var emp = await db.Employees.Where(x => x.Id == a.EmployeeId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        var rows = await db.Expenses.Where(x => x.Note.Contains("[sfa:" + a.Id + "]") || (emp != null && x.Note.Contains(emp)))
            .OrderByDescending(x => x.Date).Take(100)
            .Select(x => new { x.Id, x.Date, x.Description, x.Category, x.Amount, x.PaymentMode, x.Note }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/expenses")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CreateExpense([FromBody] SfaExpenseRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        if (req.Amount <= 0) return BadRequest(new { error = "Amount must be greater than 0." });
        var emp = await db.Employees.Where(x => x.Id == a.EmployeeId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        var e = new Expense { Date = req.Date ?? DateTime.UtcNow.Date, Description = req.Description ?? "", Category = req.Category ?? "Field", Amount = req.Amount, PaymentMode = req.PaymentMode ?? "Cash", Note = $"[sfa:{a.Id}] {(req.Note ?? "").Trim()} {(emp ?? "").Trim()}".Trim() };
        db.Expenses.Add(e);
        await db.SaveChangesAsync(ct);
        return Ok(new { e.Id, e.Date, e.Amount, e.Category, e.Description, Status = "submitted" });
    }

    [HttpGet("api/v1/sfa/my/returns")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyReturns(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var ids = await db.SalesmanCustomerAssignments.Where(x => x.SalesmanAssignmentId == a.Id && x.Active).Select(x => x.ClientId).Distinct().ToListAsync(ct);
        var rows = await db.ReturnOrders.Where(x => x.ClientId.HasValue && ids.Contains(x.ClientId.Value))
            .OrderByDescending(x => x.ReturnDate).Take(100)
            .Select(x => new { x.Id, x.ReturnNumber, x.ClientNameSnapshot, x.ReturnDate, x.Total, x.Reason }).ToListAsync(ct);
        return Ok(rows);
    }
    [HttpGet("api/v1/sfa/my/targets")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyTargets(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var now = DateTime.UtcNow.Date;
        var rows = await db.SalesTargets.Where(x => x.SalesmanAssignmentId == a.Id && x.PeriodStart <= now && x.PeriodEnd >= now)
            .OrderByDescending(x => x.PeriodStart)
            .Select(x => new { x.Id, x.PeriodType, x.PeriodStart, x.PeriodEnd, x.SalesTargetAmount, x.CollectionTargetAmount, x.NewCustomerTarget, x.Notes }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/targets")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> SaveTarget([FromBody] SaveSalesTargetRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var t = new SalesTarget { SalesmanAssignmentId = req.SalesmanAssignmentId, BranchId = req.BranchId, TerritoryId = req.TerritoryId, PeriodType = req.PeriodType ?? "monthly", PeriodStart = req.PeriodStart, PeriodEnd = req.PeriodEnd, SalesTargetAmount = req.SalesTargetAmount, CollectionTargetAmount = req.CollectionTargetAmount, NewCustomerTarget = req.NewCustomerTarget, Notes = req.Notes ?? "" };
        db.SalesTargets.Add(t);
        await db.SaveChangesAsync(ct);
        return Ok(new { t.Id });
    }
    [HttpPost("api/v1/sfa/customers/{id:guid}/geo")]
    [Authorize(Roles = "Owner,Admin,Manager,Salesman")]
    public async Task<IActionResult> SaveCustomerGeo(Guid id, [FromBody] SaveCustomerGeoRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var c = await db.Clients.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c == null) return NotFound();
        c.Latitude = req.Latitude;
        c.Longitude = req.Longitude;
        await db.SaveChangesAsync(ct);
        return Ok(new { c.Id, c.Latitude, c.Longitude });
    }
    [HttpPost("api/v1/sfa/returns")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CreateReturn([FromBody] CreateReturnOrderRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        if (req.ClientId == null || !await CanAccessClient(a, req.ClientId.Value, ct)) return Forbid();
        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == req.ClientId.Value, ct);
        if (client == null) return BadRequest(new { error = "Customer not found." });
        var items = (req.Items ?? []).Where(i => i.Quantity > 0).ToList();
        if (items.Count == 0) return BadRequest(new { error = "Add at least one item." });
        var r = new ReturnOrder { ReturnNumber = req.ReturnNumber ?? $"RET-{DateTime.UtcNow:yyyyMMddHHmmss}", InvoiceId = req.InvoiceId, InvoiceNumber = req.InvoiceNumber ?? "", ClientId = client.Id, ClientNameSnapshot = client.Name, ReturnDate = req.ReturnDate ?? DateTime.UtcNow.Date, Reason = req.Reason ?? "" };
        foreach (var it in items)
        {
            var name = (it.ProductName ?? "").Trim();
            if (name.Length == 0 && it.ProductId.HasValue) name = await db.Products.Where(p => p.Id == it.ProductId.Value).Select(p => p.Name).FirstOrDefaultAsync(ct) ?? "";
            if (name.Length == 0) return BadRequest(new { error = "Product name required." });
            var lineTotal = Math.Round(it.Quantity * it.Rate, 2);
            r.Items.Add(new ReturnOrderItem { ProductId = it.ProductId, ProductNameSnapshot = name, Quantity = it.Quantity, Rate = it.Rate, TaxPercent = it.TaxPercent, LineTotal = lineTotal });
            r.Total += lineTotal;
        }
        r.Total = Math.Round(r.Total, 2);
        db.ReturnOrders.Add(r);
        await db.SaveChangesAsync(ct);
        return Ok(new { r.Id, r.ReturnNumber, r.Total, Status = "submitted" });
    }
    [HttpPost("api/v1/sfa/attendance/start")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> AttendanceStart([FromBody] SfaAttendancePunchRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var cfg = await db.TenantSfaConfigurations.OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? new TenantSfaConfiguration();
        if (cfg.GpsCheckInRequired && (string.IsNullOrWhiteSpace(req.Lat) || string.IsNullOrWhiteSpace(req.Lng))) return BadRequest(new { error = "GPS location required for day start." });
        var day = DateTime.UtcNow.Date;
        var existing = await db.SalesmanAttendancePunches.FirstOrDefaultAsync(x => x.SalesmanAssignmentId == a.Id && x.Day == day, ct);
        if (existing != null && existing.StartAt != null) return Ok(new { existing.Id, existing.Day, existing.StartAt, existing.EndAt, already = true });
        var p = existing ?? new SalesmanAttendancePunch { SalesmanAssignmentId = a.Id, Day = day };
        p.StartAt = DateTime.UtcNow; p.StartLat = req.Lat ?? ""; p.StartLng = req.Lng ?? ""; p.Note = req.Note ?? p.Note;
        if (existing == null) db.SalesmanAttendancePunches.Add(p);
        await db.SaveChangesAsync(ct);
        return Ok(new { p.Id, p.Day, p.StartAt, p.EndAt });
    }

    [HttpPost("api/v1/sfa/attendance/end")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> AttendanceEnd([FromBody] SfaAttendancePunchRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var cfg = await db.TenantSfaConfigurations.OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? new TenantSfaConfiguration();
        if (cfg.GpsCheckOutRequired && (string.IsNullOrWhiteSpace(req.Lat) || string.IsNullOrWhiteSpace(req.Lng))) return BadRequest(new { error = "GPS location required for day end." });
        var day = DateTime.UtcNow.Date;
        var p = await db.SalesmanAttendancePunches.FirstOrDefaultAsync(x => x.SalesmanAssignmentId == a.Id && x.Day == day, ct);
        if (p == null) return BadRequest(new { error = "Start day first." });
        p.EndAt = DateTime.UtcNow; p.EndLat = req.Lat ?? ""; p.EndLng = req.Lng ?? ""; if (!string.IsNullOrWhiteSpace(req.Note)) p.Note = req.Note;
        await db.SaveChangesAsync(ct);
        return Ok(new { p.Id, p.Day, p.StartAt, p.EndAt });
    }

    [HttpGet("api/v1/sfa/attendance/today")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> AttendanceToday(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var day = DateTime.UtcNow.Date;
        var p = await db.SalesmanAttendancePunches.FirstOrDefaultAsync(x => x.SalesmanAssignmentId == a.Id && x.Day == day, ct);
        return Ok(p == null ? null : new { p.Id, p.Day, p.StartAt, p.EndAt, p.StartLat, p.StartLng, p.EndLat, p.EndLng, p.Note });
    }
    [HttpPost("api/v1/sfa/issues")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> CreateIssue([FromBody] SfaIssueRequest req, CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Subject)) return BadRequest(new { error = "Subject required." });
        if (req.ClientId.HasValue && !await CanAccessClient(a, req.ClientId.Value, ct)) return Forbid();
        var i = new SalesIssue { SalesmanAssignmentId = a.Id, ClientId = req.ClientId, Type = req.Type ?? "complaint", Subject = req.Subject.Trim(), Details = req.Details ?? "", Status = "open" };
        db.SalesIssues.Add(i);
        await db.SaveChangesAsync(ct);
        return Ok(new { i.Id, i.Status });
    }

    [HttpGet("api/v1/sfa/my/issues")]
    [Authorize(Roles = "Salesman")]
    public async Task<IActionResult> MyIssues(CancellationToken ct)
    {
        var a = await MyAssignmentAsync(ct);
        if (a == null || !IsSalesman) return Forbid();
        var rows = await db.SalesIssues.Where(x => x.SalesmanAssignmentId == a.Id).OrderByDescending(x => x.CreatedAtUtc).Take(100)
            .Select(x => new { x.Id, x.Type, x.Subject, x.Details, x.Status, x.CreatedAtUtc }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("api/v1/sfa/issues")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> ListIssues([FromQuery] string? status, CancellationToken ct)
    {
        if (!CanManage && !CanViewTeam) return Forbid();
        var q = db.SalesIssues.AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var rows = await q.OrderByDescending(x => x.CreatedAtUtc).Take(200)
            .Select(x => new { x.Id, x.SalesmanAssignmentId, x.ClientId, x.Type, x.Subject, x.Details, x.Status, x.CreatedAtUtc }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/sfa/issues/{id:guid}/status")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> UpdateIssueStatus(Guid id, [FromBody] LeadDecisionRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var i = await db.SalesIssues.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (i == null) return NotFound();
        var next = (req.Reason ?? "").Trim().ToLowerInvariant(); // reuse Reason field as status for minimal DTO
        // Accept explicit statuses; default workflow: open -> in-progress -> resolved -> closed
        if (next is not ("open" or "in-progress" or "resolved" or "closed")) return BadRequest(new { error = "Status must be open, in-progress, resolved, or closed." });
        i.Status = next;
        await db.SaveChangesAsync(ct);
        return Ok(new { i.Id, i.Status });
    }

    [HttpPost("api/v1/sfa/returns/{id:guid}/status")]
    [Authorize(Roles = "Owner,Admin,Manager")]
    public async Task<IActionResult> UpdateReturnStatus(Guid id, [FromBody] LeadDecisionRequest req, CancellationToken ct)
    {
        if (!CanManage) return Forbid();
        var r = await db.ReturnOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (r == null) return NotFound();
        var next = (req.Reason ?? "").Trim().ToLowerInvariant();
        if (next is not ("submitted" or "approved" or "received" or "rejected" or "closed")) return BadRequest(new { error = "Status must be submitted, approved, received, rejected, or closed." });
        r.Reason = string.IsNullOrWhiteSpace(r.Reason) ? $"[status:{next}]" : System.Text.RegularExpressions.Regex.Replace(r.Reason, @"\[status:[^\]]+\]", $"[status:{next}]");
        if (!r.Reason.Contains($"[status:{next}]")) r.Reason += $" [status:{next}]";
        await db.SaveChangesAsync(ct);
        return Ok(new { r.Id, status = next });
    }
    private static SalesLeadDto ToLeadDto(SalesLead x) => new(x.Id, x.SalesmanAssignmentId, x.BusinessName, x.ContactName, x.Phone, x.Email, x.Gstin, x.Address, x.City, x.State, x.Pin, x.Status, x.RejectionReason, x.ApprovedClientId);
}






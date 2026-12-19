using System.Security.Claims;
using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class PayrollIdempotencyTests
{
    public enum PayrollWrite
    {
        RunCreate, RunApprove, RunFinalize, PayslipGenerate,
        PaymentCreate, PaymentStatus, SettlementCreate, SettlementUpdate
    }

    public static TheoryData<PayrollWrite> Writes => new()
    {
        PayrollWrite.RunCreate, PayrollWrite.RunApprove, PayrollWrite.RunFinalize, PayrollWrite.PayslipGenerate,
        PayrollWrite.PaymentCreate, PayrollWrite.PaymentStatus, PayrollWrite.SettlementCreate, PayrollWrite.SettlementUpdate
    };

    [Theory]
    [MemberData(nameof(Writes))]
    public async Task SameKey_ReplaysSavedResponse(PayrollWrite write)
    {
        await using var db = NewDb();
        var fx = new Fixture(db, write, "tenant-a", "user-1");

        var first = await fx.Invoke("key-1");
        var afterFirst = await fx.WrittenCountAsync();
        var second = await fx.Invoke("key-1");

        Assert.IsType<OkObjectResult>(first);
        Assert.IsType<OkObjectResult>(second);
        var id = EntityId(first);
        Assert.NotNull(id);
        Assert.Equal(id, EntityId(second));
        Assert.Equal(afterFirst, await fx.WrittenCountAsync());
        var command = await db.FinancialCommands.SingleAsync();
        Assert.DoesNotContain("key-1", command.KeyHash);
    }

    [Theory]
    [MemberData(nameof(Writes))]
    public async Task DifferentKeys_AreNotReplays(PayrollWrite write)
    {
        await using var db = NewDb();
        var fx = new Fixture(db, write, "tenant-a", "user-1");

        Assert.IsType<OkObjectResult>(await fx.Invoke("key-1"));
        Assert.IsType<OkObjectResult>(await fx.Invoke("key-2"));

        Assert.Equal(2, await db.FinancialCommands.CountAsync());
    }

    [Theory]
    [MemberData(nameof(Writes))]
    public async Task MissingKey_IsRejected(PayrollWrite write)
    {
        await using var db = NewDb();
        var fx = new Fixture(db, write, "tenant-a", "user-1");
        var before = await fx.WrittenCountAsync();

        var result = await fx.Invoke(null);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(before, await fx.WrittenCountAsync());
        Assert.Empty(await db.FinancialCommands.ToListAsync());
    }

    [Theory]
    [MemberData(nameof(Writes))]
    public async Task Keys_AreScopedToTenantAndUser(PayrollWrite write)
    {
        await using var db = NewDb();
        _ = new Fixture(db, write, "tenant-a", "user-1");

        Assert.IsType<OkObjectResult>(await new Fixture(db, write, "tenant-a", "user-1").Invoke("same-key"));
        Assert.IsType<OkObjectResult>(await new Fixture(db, write, "tenant-a", "user-2").Invoke("same-key"));
        Assert.IsType<OkObjectResult>(await new Fixture(db, write, "tenant-b", "user-1").Invoke("same-key"));

        var hashes = await db.FinancialCommands.Select(c => c.KeyHash).ToListAsync();
        Assert.Equal(3, hashes.Count);
        Assert.Equal(3, hashes.Distinct().Count());
    }

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"payroll-idempotency-{Guid.NewGuid():N}").Options);

    private static async Task<IActionResult> AsAction<T>(Task<ActionResult<T>> task)
    {
        var result = await task;
        return result.Result ?? new ObjectResult(result.Value);
    }

    private static object? Value(IActionResult result) => result switch
    {
        OkObjectResult ok => ok.Value,
        ObjectResult objectResult => objectResult.Value,
        _ => null
    };

    private static Guid? EntityId(IActionResult result) => Value(result) switch
    {
        PayrollRun run => run.Id,
        Payslip payslip => payslip.Id,
        SalaryPayment payment => payment.Id,
        PayrollSettlement settlement => settlement.Id,
        List<Payslip> payslips => payslips.FirstOrDefault()?.Id,
        _ => null
    };

    private sealed class Fixture
    {
        private readonly PayrollWrite _write;
        private readonly PayrollRunsController _runs;
        private readonly PayslipsController _payslips;
        private readonly SalaryPaymentsController _payments;
        private readonly PayrollSettlementsController _settlements;
        private readonly HttpRequest _request;
        private readonly Guid _periodId;
        private readonly Guid _runId;
        private readonly Guid _employeeId;
        private readonly Guid _paymentId;
        private readonly Guid _settlementId;

        public AppDbContext Db { get; }

        public Fixture(AppDbContext db, PayrollWrite write, string tenant, string user)
        {
            Db = db;
            _write = write;

            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, user) }, "test"))
            };
            var services = new ServiceCollection();
            services.AddSingleton<ITenantContext>(new FakeTenant(tenant));
            http.RequestServices = services.BuildServiceProvider();
            _request = http.Request;

            var context = new ControllerContext { HttpContext = http };
            _runs = new PayrollRunsController(db) { ControllerContext = context };
            _payslips = new PayslipsController(db) { ControllerContext = context };
            _payments = new SalaryPaymentsController(db) { ControllerContext = context };
            _settlements = new PayrollSettlementsController(db) { ControllerContext = context };

            (_periodId, _runId, _employeeId, _paymentId, _settlementId) = EnsureSeed(db);
        }

        public async Task<IActionResult> Invoke(string? key)
        {
            if (key is null) _request.Headers.Remove("Idempotency-Key");
            else _request.Headers["Idempotency-Key"] = key;

            return _write switch
            {
                PayrollWrite.RunCreate => await AsAction(_runs.Create(new PayrollRun { PayrollPeriodId = _periodId }, default)),
                PayrollWrite.RunApprove => await _runs.Approve(_runId, default),
                PayrollWrite.RunFinalize => await _runs.Finalize(_runId, default),
                PayrollWrite.PayslipGenerate => await AsAction(_payslips.Generate(_runId, default)),
                PayrollWrite.PaymentCreate => await AsAction(_payments.Create(NewPayment(), default)),
                PayrollWrite.PaymentStatus => await _payments.UpdateStatus(_paymentId, new UpdateSalaryPaymentStatusRequest(new[] { "paid", "failed", "processing" }[Db.FinancialCommands.Count() % 3]), default),
                PayrollWrite.SettlementCreate => await AsAction(_settlements.Create(NewSettlement(), default)),
                PayrollWrite.SettlementUpdate => await _settlements.Update(_settlementId, NewSettlement(), default),
                _ => throw new ArgumentOutOfRangeException(nameof(_write))
            };
        }

        public Task<int> WrittenCountAsync() => _write switch
        {
            PayrollWrite.RunCreate or PayrollWrite.RunApprove or PayrollWrite.RunFinalize => Db.PayrollRuns.CountAsync(),
            PayrollWrite.PayslipGenerate => Db.Payslips.CountAsync(),
            PayrollWrite.PaymentCreate or PayrollWrite.PaymentStatus => Db.SalaryPayments.CountAsync(),
            PayrollWrite.SettlementCreate or PayrollWrite.SettlementUpdate => Db.PayrollSettlements.CountAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(_write))
        };

        private static SalaryPayment NewPayment() => new()
        {
            EmployeeId = Guid.NewGuid(), Amount = 100m, Date = DateTime.UtcNow.Date, Status = "pending"
        };

        private static PayrollSettlement NewSettlement() => new()
        {
            EmployeeId = Guid.NewGuid(), Amount = 50m, Status = "draft", Note = "note"
        };

        private static (Guid PeriodId, Guid RunId, Guid EmployeeId, Guid PaymentId, Guid SettlementId) EnsureSeed(AppDbContext db)
        {
            var period = db.PayrollPeriods.FirstOrDefault();
            if (period is null)
            {
                period = new PayrollPeriod { Year = 2026, Month = 11 };
                db.PayrollPeriods.Add(period);
            }
            var run = db.PayrollRuns.FirstOrDefault();
            if (run is null)
            {
                run = new PayrollRun { PayrollPeriodId = period.Id, Status = "approved" };
                db.PayrollRuns.Add(run);
            }
            var employee = db.Employees.FirstOrDefault();
            if (employee is null)
            {
                employee = new Employee { Name = "Payroll Test", MonthlySalary = 100m, Active = true };
                db.Employees.Add(employee);
            }
            var payment = db.SalaryPayments.FirstOrDefault();
            if (payment is null)
            {
                payment = NewPayment();
                db.SalaryPayments.Add(payment);
            }
            var settlement = db.PayrollSettlements.FirstOrDefault();
            if (settlement is null)
            {
                settlement = NewSettlement();
                db.PayrollSettlements.Add(settlement);
            }
            db.SaveChanges();
            return (period.Id, run.Id, employee.Id, payment.Id, settlement.Id);
        }
    }

    private sealed class FakeTenant(string? key) : ITenantContext
    {
        public string? TenantKey => key; public string? BranchId => null;
    }
}


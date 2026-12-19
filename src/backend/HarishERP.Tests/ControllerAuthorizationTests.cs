using System.Reflection;
using HarishERP.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace HarishERP.Tests;

public class ControllerAuthorizationTests
{
    [Theory]
    [InlineData(typeof(ProfilesController), nameof(ProfilesController.Create), "Owner,Admin")]
    [InlineData(typeof(ProfilesController), nameof(ProfilesController.Delete), "Owner,Admin")]
    [InlineData(typeof(BranchesController), nameof(BranchesController.Create), "Owner,Admin")]
    [InlineData(typeof(BranchesController), nameof(BranchesController.Update), "Owner,Admin")]
    [InlineData(typeof(BranchesController), nameof(BranchesController.Delete), "Owner,Admin")]
    [InlineData(typeof(DeliveryPersonsController), nameof(DeliveryPersonsController.Create), "Owner,Admin")]
    [InlineData(typeof(DeliveryPersonsController), nameof(DeliveryPersonsController.Delete), "Owner,Admin")]
    [InlineData(typeof(ReconcileController), nameof(ReconcileController.ReconcileStock), "Owner,Admin")]
    [InlineData(typeof(ReconcileController), nameof(ReconcileController.ReconcileBillPayments), "Owner,Admin")]
    [InlineData(typeof(JournalController), nameof(JournalController.Create), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(JournalController), nameof(JournalController.YearEndClose), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(JournalController), nameof(JournalController.Reverse), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(JournalController), nameof(JournalController.OpeningBalance), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(JournalController), nameof(JournalController.InvoicePayment), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(JournalController), nameof(JournalController.Delete), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(ClientCreditsController), nameof(ClientCreditsController.GetCredit), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(ClientCreditsController), nameof(ClientCreditsController.ApplyCredit), "Owner,Admin,Accountant,Approver")]
    [InlineData(typeof(MetaController), nameof(MetaController.Set), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(MetaController), nameof(MetaController.Increment), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(DeliveriesController), nameof(DeliveriesController.List), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(DeliveriesController), nameof(DeliveriesController.Create), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(DeliveriesController), nameof(DeliveriesController.Delete), "Owner,Admin")]
    [InlineData(typeof(DeliveriesController), nameof(DeliveriesController.ActiveLocations), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(InvoicesController), nameof(InvoicesController.Delete), "Owner,Admin")]
    [InlineData(typeof(ClientsController), nameof(ClientsController.Delete), "Owner,Admin")]
    [InlineData(typeof(ProductsController), nameof(ProductsController.Delete), "Owner,Admin")]
    [InlineData(typeof(PurchasesController), nameof(PurchasesController.Delete), "Owner,Admin")]
    [InlineData(typeof(OrdersController), nameof(OrdersController.Delete), "Owner,Admin")]
    [InlineData(typeof(ReceiptsController), nameof(ReceiptsController.Delete), "Owner,Admin")]
    public void MutationsRequireRoles(Type controller, string method, string expectedRoles)
    {
        var authorize = controller.GetMethod(method)!
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .LastOrDefault(a => !string.IsNullOrWhiteSpace(a.Roles));

        Assert.NotNull(authorize);
        Assert.Equal(expectedRoles, authorize!.Roles);
    }

    [Theory]
    [InlineData(typeof(AttachmentsController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(ClientsController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(ProductsController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(InvoicesController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(PurchasesController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(OrdersController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(ExpensesController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(InventoryOpsController), "Owner,Admin,Accountant,Staff,Approver")]
    [InlineData(typeof(ConfigurationController), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(PrintSettingsController), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    [InlineData(typeof(UpiController), "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public void ControllersRequireRoles(Type controller, string expectedRoles)
    {
        var authorize = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .LastOrDefault(a => !string.IsNullOrWhiteSpace(a.Roles));
        Assert.NotNull(authorize);
        Assert.Equal(expectedRoles, authorize!.Roles);
    }
}

using ZEmpireAutoAccessories.Controllers;
using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Tests;

public class JobOrderRuleTests
{
    private static JobOrder AddJob(Data.ApplicationDbContext db, string status = "In Progress")
    {
        var job = new JobOrder { JobOrderID = 7, JobOrderNumber = "JO-2026-0007", CustomerID = 1, VehicleID = 1, UserId = TestDb.User, Status = status };
        db.JobOrders.Add(job);
        db.SaveChanges();
        return job;
    }

    private static void AddInvoice(Data.ApplicationDbContext db, string status, decimal paid) =>
        db.ServiceInvoices.Add(new ServiceInvoice
        {
            ServiceInvoiceID = 1, InvoiceNumber = "SI-2026-0001", JobOrderID = 7, CustomerID = 1,
            UserId = TestDb.User, PaymentModeID = 1, Status = status, TotalAmount = 4500, AmountPaid = paid,
        });

    [Fact]
    public async Task A_job_cannot_be_completed_before_its_vehicle_checklist()
    {
        using var db = TestDb.Create();
        var job = AddJob(db);

        var refusal = await JobOrderController.StatusRefusal(db, job, "Completed");

        Assert.NotNull(refusal);
        Assert.Contains("checklist", refusal);
    }

    [Fact]
    public async Task A_job_with_its_checklist_can_be_completed()
    {
        using var db = TestDb.Create();
        var job = AddJob(db);
        db.VehicleChecklists.Add(new VehicleChecklist { ChecklistID = 1, JobOrderID = 7, UserId = TestDb.User });
        db.SaveChanges();

        Assert.Null(await JobOrderController.StatusRefusal(db, job, "Completed"));
    }

    [Fact]
    public async Task A_paid_job_cannot_be_cancelled()
    {
        using var db = TestDb.Create();
        var job = AddJob(db);
        AddInvoice(db, "Paid", 4500);
        db.SaveChanges();

        var refusal = await JobOrderController.StatusRefusal(db, job, "Cancelled");

        Assert.Contains("SI-2026-0001", refusal);
    }

    [Fact]
    public async Task A_job_with_a_down_payment_cannot_be_cancelled()
    {
        using var db = TestDb.Create();
        var job = AddJob(db);
        AddInvoice(db, "Pending", 1000);
        db.SaveChanges();

        Assert.NotNull(await JobOrderController.StatusRefusal(db, job, "Cancelled"));
    }

    [Fact]
    public async Task A_paid_completed_job_cannot_be_reopened()
    {
        using var db = TestDb.Create();
        var job = AddJob(db, "Completed");
        AddInvoice(db, "Paid", 4500);
        db.SaveChanges();

        var refusal = await JobOrderController.StatusRefusal(db, job, "In Progress");

        Assert.Contains("reopening", refusal);
    }

    [Fact]
    public async Task An_unpaid_job_can_be_cancelled()
    {
        using var db = TestDb.Create();
        var job = AddJob(db);
        AddInvoice(db, "Pending", 0);
        db.SaveChanges();

        Assert.Null(await JobOrderController.StatusRefusal(db, job, "Cancelled"));
    }

    [Fact]
    public async Task Keeping_the_same_status_is_always_allowed()
    {
        using var db = TestDb.Create();
        var job = AddJob(db, "Completed");

        Assert.Null(await JobOrderController.StatusRefusal(db, job, "Completed"));
    }

    [Fact]
    public void Only_product_lines_have_a_quantity_to_change()
    {
        Assert.NotNull(JobOrderController.LineQuantityRefusal(null, 5, null));
        Assert.NotNull(JobOrderController.LineQuantityRefusal(3, null, UnitOfMeasure.PanelUnit));
        Assert.NotNull(JobOrderController.LineQuantityRefusal(null, null, null));
        Assert.Null(JobOrderController.LineQuantityRefusal(3, null, UnitOfMeasure.Meter));
    }
}

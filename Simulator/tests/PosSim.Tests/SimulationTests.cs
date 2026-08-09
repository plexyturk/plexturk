using PosSim.Core;
using Xunit;

namespace PosSim.Tests;

public class ChangeTests
{
    [Fact]
    public void PlanChange_uses_largest_denominations_first()
    {
        var inventory = CashInventory.CreateDefault();
        var plan = inventory.PlanChange(3785); // 37,85 €

        Assert.Equal(3785, plan.Dispensed);
        Assert.Equal(0, plan.NotDispensed);
        Assert.False(plan.IsShort);
        Assert.Equal(2000, plan.Items[0].Value); // en büyük uyan kupürden başlar
    }

    [Fact]
    public void PlanChange_is_empty_when_nothing_owed()
    {
        var plan = CashInventory.CreateDefault().PlanChange(0);
        Assert.Empty(plan.Items);
        Assert.Equal(0, plan.Dispensed);
    }

    [Fact]
    public void PlanChange_reports_shortfall_when_small_denominations_are_gone()
    {
        var inventory = CashInventory.CreateDefault();
        inventory.DrainSmallDenominations();   // sadece 50 € ve 20 € kalır

        var plan = inventory.PlanChange(2750); // 27,50 € para üstü

        Assert.Equal(2000, plan.Dispensed);    // yalnızca 20 € verilebilir
        Assert.Equal(750, plan.NotDispensed);  // 7,50 € kasiyerin elinden
        Assert.True(plan.IsShort);
    }

    [Fact]
    public void PlanChange_does_not_exceed_available_pieces()
    {
        var inventory = CashInventory.CreateDefault();
        inventory.DrainSmallDenominations();

        // Kasada 15 adet 50 € ve 15 adet 20 € var → en fazla 1050 €
        var plan = inventory.PlanChange(200000);

        Assert.Equal(15 * 5000 + 15 * 2000, plan.Dispensed);
        Assert.Equal(200000 - plan.Dispensed, plan.NotDispensed);
    }

    [Fact]
    public void Apply_removes_dispensed_pieces_from_inventory()
    {
        var inventory = CashInventory.CreateDefault();
        var before = inventory.PiecesOf(2000);

        var plan = inventory.PlanChange(2000);
        inventory.Apply(plan);

        Assert.Equal(before - 1, inventory.PiecesOf(2000));
    }
}

public class SessionTests
{
    private static DeviceSession NewSession()
    {
        var session = new DeviceSession(DeviceKind.CashDro) { StepMs = 50 };
        return session;
    }

    [Fact]
    public async Task Payment_completes_when_enough_cash_is_inserted()
    {
        var session = NewSession();
        var completion = session.StartPaymentAsync(1250, "op-1");

        Assert.Equal(SessionState.WaitingPayment, session.State);

        session.Insert(1000);
        Assert.Equal(SessionState.WaitingPayment, session.State); // henüz yetmiyor
        session.Insert(500);                                      // 15,00 € oldu

        var outcome = await completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(TransactionOutcome.Completed, outcome);
        Assert.Equal(SessionState.Completed, session.State);
        Assert.Equal(1500, session.Inserted);
        Assert.Equal(250, session.Change.Dispensed);   // 2,50 € para üstü
        Assert.Equal(0, session.Change.NotDispensed);
    }

    [Fact]
    public async Task Inserted_cash_enters_the_vault_and_change_leaves_it()
    {
        var session = NewSession();
        var fiftiesBefore = session.Inventory.PiecesOf(5000);

        var completion = session.StartPaymentAsync(4500, "op-2");
        session.Insert(5000);
        await completion.WaitAsync(TimeSpan.FromSeconds(5));

        // 50 € kasaya girdi, para üstü olarak 5 € çıktı.
        Assert.Equal(fiftiesBefore + 1, session.Inventory.PiecesOf(5000));
        Assert.Equal(500, session.Change.Dispensed);
    }

    [Fact]
    public async Task Change_shortage_fault_reports_undispensed_amount()
    {
        var session = NewSession();
        session.Faults.ChangeShortage = true;

        // 37,50 € para üstü gerekiyor; kasada yalnızca 50 € ve 20 € var,
        // dolayısıyla 20 € verilebilir, kalan 17,50 € verilemez.
        var completion = session.StartPaymentAsync(1250, "op-3");
        session.Insert(5000);
        await completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(session.Change.IsShort);
        Assert.Equal(2000, session.Change.Dispensed);
        Assert.Equal(1750, session.Change.NotDispensed);
        Assert.Equal(3750, session.Change.Dispensed + session.Change.NotDispensed);
    }

    [Fact]
    public async Task Rejected_note_is_not_counted_and_flow_continues()
    {
        var session = NewSession();
        session.Faults.RejectFirstNote = true;

        var completion = session.StartPaymentAsync(1000, "op-4");

        session.Insert(2000);                       // ilk banknot reddedilir
        Assert.Equal(SessionState.NoteRejected, session.State);
        Assert.Equal(0, session.Inserted);

        await Task.Delay(300);                      // cihaz tekrar para bekler
        session.Insert(2000);
        var outcome = await completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(TransactionOutcome.Completed, outcome);
        Assert.Equal(2000, session.Inserted);
    }

    [Fact]
    public async Task Device_error_fault_ends_the_transaction_with_error()
    {
        var session = NewSession();
        session.Faults.DeviceError = true;

        var completion = session.StartPaymentAsync(1000, "op-5");
        session.Insert(1000);

        var outcome = await completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(TransactionOutcome.Error, outcome);
        Assert.Equal(SessionState.Error, session.State);
    }

    [Fact]
    public async Task Cancel_refunds_exactly_what_was_inserted()
    {
        var session = NewSession();
        var completion = session.StartPaymentAsync(5000, "op-6");

        session.Insert(2000);
        session.Insert(500);
        session.RequestCancel();

        var outcome = await completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(TransactionOutcome.Cancelled, outcome);
        Assert.Equal(2500, session.Change.Dispensed);      // iade
        Assert.Equal(0, session.Change.NotDispensed);
    }

    [Fact]
    public async Task Auto_mode_pays_without_operator_input()
    {
        var session = NewSession();
        session.Mode = DecisionMode.Auto;

        var completion = session.StartPaymentAsync(1250, "op-7");
        var outcome = await completion.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(TransactionOutcome.Completed, outcome);
        Assert.True(session.Inserted >= 1250);
    }

    [Fact]
    public void Log_keeps_entries_for_the_ui()
    {
        var session = NewSession();
        session.Write("POS→CİHAZ", "test");
        Assert.Contains(session.Log, entry => entry.Text == "test");
    }
}

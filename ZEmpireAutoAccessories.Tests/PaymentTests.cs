using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Tests;

public class PaymentTests
{
    [Fact]
    public void Cash_over_the_total_gives_change()
    {
        var r = InvoicePayment.Apply(total: 4500, alreadyPaid: 0, tendered: 5000, settlesExactly: false);

        Assert.Equal(5000, r.PaidAfter);
        Assert.Equal(4500, r.Applied);
        Assert.Equal(500, r.Change);
        Assert.Equal("Full payment", r.Note);
        Assert.True(r.Settled(4500));
    }

    [Fact]
    public void A_transfer_over_the_total_is_charged_the_total_only()
    {
        var r = InvoicePayment.Apply(total: 4500, alreadyPaid: 0, tendered: 5000, settlesExactly: true);

        Assert.Equal(4500, r.Tendered);
        Assert.Equal(4500, r.PaidAfter);
        Assert.Equal(0, r.Change);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Less_than_the_total_is_a_down_payment_with_no_change(bool settlesExactly)
    {
        var r = InvoicePayment.Apply(total: 4500, alreadyPaid: 0, tendered: 1000, settlesExactly);

        Assert.Equal(1000, r.PaidAfter);
        Assert.Equal(1000, r.Applied);
        Assert.Equal(0, r.Change);
        Assert.Equal("Down payment", r.Note);
        Assert.False(r.Settled(4500));
    }

    [Fact]
    public void The_balance_after_a_deposit_is_counted_against_what_is_still_owed()
    {
        var r = InvoicePayment.Apply(total: 4500, alreadyPaid: 1000, tendered: 4000, settlesExactly: false);

        Assert.Equal(3500, r.Applied);
        Assert.Equal(5000, r.PaidAfter);
        Assert.Equal(500, r.Change);
        Assert.Equal("Balance", r.Note);
    }

    [Theory]
    [InlineData(4500, 5000, 500)]
    [InlineData(4500, 4500, 0)]
    [InlineData(4500, 1000, 0)]
    public void Change_is_only_ever_the_overpayment(decimal total, decimal paid, decimal change) =>
        Assert.Equal(change, InvoicePayment.ChangeFor(total, paid));

    [Fact]
    public void Only_cash_gives_change_by_default()
    {
        Assert.False(PaymentModes.SettlesExactly("Cash"));
        Assert.False(PaymentModes.SettlesExactly(" Cash "));
        Assert.True(PaymentModes.SettlesExactly("GCash"));
        Assert.True(PaymentModes.SettlesExactly("Bank Transfers"));
        Assert.True(PaymentModes.SettlesExactly(null));
    }

    [Fact]
    public void Cash_needs_no_proof_but_transfers_do()
    {
        Assert.False(PaymentModes.NeedsProof("Cash"));
        Assert.True(PaymentModes.NeedsProof("GCash"));
        Assert.False(PaymentModes.NeedsProof(null));
    }
}

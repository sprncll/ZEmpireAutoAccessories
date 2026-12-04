using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;

namespace ZEmpireAutoAccessories.Tests;

public class UiRuleTests
{
    [Theory]
    [InlineData("Pending", 0, 1000, "badge-unpaid", "Unpaid")]
    [InlineData("Pending", 300, 1000, "badge-partial", "Part paid")]
    [InlineData("Paid", 1000, 1000, "badge-paid", "Paid")]
    [InlineData("Cancelled", 0, 1000, "badge-cancelled", "Cancelled")]
    [InlineData("Refunded", 1000, 1000, "badge-refunded", "Refunded")]
    public void Invoice_status_reads_as_the_counter_says_it(string status, decimal paid, decimal total, string css, string text)
    {
        var badge = StatusBadge.Invoice(status, paid, total);
        Assert.Equal(css, badge.Css);
        Assert.Equal(text, badge.Text);
    }

    [Theory]
    [InlineData("DeleteConfirmed", "Deleted", "deleted")]
    [InlineData("RemoveLine", "Removed", "deleted")]
    [InlineData("Create", "Added", null)]
    [InlineData("AddLine", "Added", null)]
    [InlineData("SetStatus", "Status changed", null)]
    [InlineData("Edit", "Saved", null)]
    public void The_pop_up_says_what_was_done(string action, string text, string? kind)
    {
        var (t, k) = SavedToast.For(action);
        Assert.Equal(text, t);
        Assert.Equal(kind, k);
    }
}

public class PersonNameInitialsTests
{
    [Theory]
    [InlineData("Juan Dela Cruz", "JD")]
    [InlineData("  maria   santos ", "MS")]
    [InlineData("Cher", "C")]
    [InlineData("", "?")]
    [InlineData(null, "?")]
    public void Initials_are_the_first_two_words(string? name, string expected) =>
        Assert.Equal(expected, ZEmpireAutoAccessories.Models.PersonName.Initials(name));

    [Fact]
    public void Initials_use_the_given_fallback() =>
        Assert.Equal("U", ZEmpireAutoAccessories.Models.PersonName.Initials(" ", "U"));
}

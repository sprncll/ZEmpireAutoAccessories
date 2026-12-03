using ZEmpireAutoAccessories.Services;

namespace ZEmpireAutoAccessories.Tests;

public class DatabaseScriptTests
{
    [Fact]
    public void Scripts_split_on_GO_lines_and_drop_USE()
    {
        var sql = "USE ZEmpire;   -- hosted copy differs\nSELECT 1;\nGO\n/* only a comment */\ngo -- trailing\nSELECT 2;\n  GO  \n";

        var batches = DatabaseScripts.Batches(sql);

        Assert.Equal(2, batches.Count);
        Assert.DoesNotContain("USE", batches[0]);
        Assert.Contains("SELECT 1", batches[0]);
        Assert.Contains("SELECT 2", batches[1]);
    }

    [Fact]
    public void GO_inside_a_line_does_not_split() =>
        Assert.Single(DatabaseScripts.Batches("PRINT 'GO home';\nSELECT 'GO';"));

    [Fact]
    public void Every_listed_script_is_built_into_the_app()
    {
        foreach (var s in DatabaseScripts.All)
            Assert.False(string.IsNullOrWhiteSpace(DatabaseScripts.Text(s.File)), s.File + " is not embedded");
    }
}

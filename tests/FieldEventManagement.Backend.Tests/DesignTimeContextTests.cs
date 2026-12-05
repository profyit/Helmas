using FieldEventManagement.Backend.Persistence;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class DesignTimeContextTests
{
    [Theory]
    [InlineData(true, "Backend:SqlConnectionString")]
    [InlineData(false, "Backend:SqlRetryCount")]
    public void EfToolingRejectsMissingConnectionsAndNegativeRetryBudgets(bool missingConnection, string field)
    {
        var connection = missingConnection ? " " : "Server=unused-server;Database=DesignTest;Integrated Security=True;Encrypt=True";
        var retries = missingConnection ? "0" : "-1";
        var error = Assert.Throws<InvalidOperationException>(() => new AppDbContextFactory().CreateDbContext(
            [$"--Backend:SqlConnectionString={connection}", $"--Backend:SqlRetryCount={retries}"]));
        Assert.Contains(field, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("unused-server", error.Message, StringComparison.Ordinal);
    }
}

using FieldEventManagement.Agent.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Unit")]
public sealed class DesignTimeContextTests
{
    [Fact]
    public void EfToolingUsesTheExplicitDurableDatabasePath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"field-events-design-{Guid.NewGuid():N}.db");
        using var context = new AgentDbContextFactory().CreateDbContext([$"--ConnectionStrings:AgentDatabase=Data Source={path};Pooling=False"]);
        Assert.Equal(path, new SqliteConnectionStringBuilder(context.Database.GetConnectionString()).DataSource);
        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", context.Database.ProviderName);
        Assert.False(File.Exists(path));
        Assert.NotEmpty(context.Database.GetMigrations());
    }
}

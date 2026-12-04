using FieldEventManagement.Backend.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class BackendOptionsTests
{
    [Fact]
    public void DesignTimeSqlStrategyUsesConfiguredRetryBudget()
    {
        using var context = new FieldEventManagement.Backend.Persistence.AppDbContextFactory().CreateDbContext([
            "--Backend:SqlConnectionString=Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=false",
            "--Backend:SqlRetryCount=7"
        ]);
        var strategy = Assert.IsAssignableFrom<Microsoft.EntityFrameworkCore.Storage.ExecutionStrategy>(context.Database.CreateExecutionStrategy());
        Assert.Equal(7, strategy.MaxRetryCount);
    }
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(7, true)]
    public void SqlRetryBudgetMustBeNonNegative(int retries, bool valid)
    {
        var options = ValidOptions();
        options.SqlRetryCount = retries;
        Assert.Equal(valid, new BackendOptionsValidator().Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData(-1d, false)]
    [InlineData(0d, false)]
    [InlineData(120000d, true)]
    [InlineData(4294967295d, false)]
    public void InitializationDeadlineMustFitThePositiveTimerRange(double milliseconds, bool valid)
    {
        var options = ValidOptions();
        options.InitializationTimeout = TimeSpan.FromMilliseconds(milliseconds);
        Assert.Equal(valid, new BackendOptionsValidator().Validate(null, options).Succeeded);
    }

    private static BackendOptions ValidOptions() => new()
    {
        SqlConnectionString = "Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=false",
        AllowedOrigins = ["https://localhost:4200"]
    };

    [Theory]
    [InlineData("https://localhost:4200", true)]
    [InlineData("http://localhost:4200", false)]
    [InlineData("*", false)]
    [InlineData("https://localhost:4200/path", false)]
    [InlineData("https://localhost:4200/", false)]
    [InlineData("https://user@localhost:4200", false)]
    public void OriginsMustBeExplicitHttpsOrigins(string origin, bool valid)
    {
        var options = new BackendOptions
        {
            SqlConnectionString = "Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=false",
            AllowedOrigins = [origin]
        };
        Assert.Equal(valid, new BackendOptionsValidator().Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a connection string")]
    [InlineData("Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=false")]
    [InlineData("Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=true")]
    public void MissingOrInsecureDatabaseConfigurationIsRejected(string connection)
    {
        Assert.False(new BackendOptionsValidator().Validate(null, new BackendOptions
        {
            SqlConnectionString = connection,
            AllowedOrigins = ["https://localhost:4200"]
        }).Succeeded);
    }

    [Theory]
    [InlineData("Server=localhost;Integrated Security=true;Encrypt=true", false)]
    [InlineData("Database=FieldEvents;Integrated Security=true;Encrypt=true", false)]
    [InlineData("Server=localhost;Database=FieldEvents;User ID=demo;Encrypt=true", false)]
    [InlineData("Server=localhost;Database=FieldEvents;Password=private-sql-secret;Encrypt=true", false)]
    [InlineData("Server=localhost;Database=FieldEvents;User ID=demo;Password=private-sql-secret;Encrypt=true", true)]
    [InlineData("Server=localhost;Database=FieldEvents;Authentication=Active Directory Integrated;Encrypt=true", true)]
    public void DatabaseIdentityRequiresExplicitAuthenticationWithoutLeakingConnectionValues(string connection, bool expected)
    {
        var options = ValidOptions(); options.SqlConnectionString = connection;
        var result = new BackendOptionsValidator().Validate(null, options);
        Assert.Equal(expected, result.Succeeded);
        if (!expected)
        {
            Assert.True(result.Failed);
            Assert.All(result.Failures, failure => Assert.DoesNotContain("private-sql-secret", failure));
        }
    }

    [Theory]
    [InlineData("https://localhost:4200?query=value")]
    [InlineData("https://localhost:4200#fragment")]
    public void CorsOriginsCannotContainQueryOrFragment(string origin)
    {
        var options = ValidOptions(); options.AllowedOrigins = [origin];
        Assert.True(new BackendOptionsValidator().Validate(null, options).Failed);
        options.AllowedOrigins = [];
        Assert.True(new BackendOptionsValidator().Validate(null, options).Failed);
    }
}

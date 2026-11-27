using FieldEventManagement.Backend.Infrastructure;

namespace FieldEventManagement.Backend.Tests;

public sealed class BackendOptionsTests
{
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
        Assert.Equal(valid, BackendOptions.IsValid(options));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a connection string")]
    [InlineData("Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=false")]
    [InlineData("Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=true")]
    public void MissingOrInsecureDatabaseConfigurationIsRejected(string connection)
    {
        Assert.False(BackendOptions.IsValid(new BackendOptions
        {
            SqlConnectionString = connection,
            AllowedOrigins = ["https://localhost:4200"]
        }));
    }
}

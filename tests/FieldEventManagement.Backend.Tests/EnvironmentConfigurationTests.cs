using FieldEventManagement.Backend.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class EnvironmentConfigurationTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public void EnvironmentFilesRequireAnExplicitProductionOrigin(string environment, bool validWithDatabase)
    {
        using var configuration = new ConfigurationManager();
        configuration.SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile($"appsettings.{environment}.json");
        Assert.Equal("", configuration["Backend:SqlConnectionString"]);
        configuration["Backend:SqlConnectionString"] = "Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=false";
        var options = configuration.GetSection(BackendOptions.SectionName).Get<BackendOptions>();
        Assert.NotNull(options);
        Assert.Equal(validWithDatabase, new BackendOptionsValidator().Validate(null, options).Succeeded);
    }
}

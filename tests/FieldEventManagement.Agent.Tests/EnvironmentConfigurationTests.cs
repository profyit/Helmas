using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.Configuration;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Unit")]
public sealed class EnvironmentConfigurationTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public void ProductionRequiresAnExplicitBackendWhileDevelopmentHasALocalAddress(string environment, bool valid)
    {
        using var configuration = new ConfigurationManager();
        configuration.SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile($"appsettings.{environment}.json");
        var options = configuration.GetSection(DeliveryOptions.SectionName).Get<DeliveryOptions>();
        Assert.NotNull(options);
        Assert.Equal(valid, new DeliveryOptionsValidator().Validate(null, options).Succeeded);
    }
}

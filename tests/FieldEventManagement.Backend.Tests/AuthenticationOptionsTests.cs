using FieldEventManagement.Backend.Authentication;
using Microsoft.Extensions.Hosting;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class AuthenticationOptionsTests
{
    [Theory]
    [InlineData("issuer")]
    [InlineData("origin")]
    [InlineData("access")]
    [InlineData("session")]
    [InlineData("code")]
    [InlineData("queue")]
    [InlineData("timeout")]
    [InlineData("body")]
    [InlineData("window")]
    public void InvalidIdentitySettingsFailWithoutDisclosingValues(string field)
    {
        var settings = Valid();
        switch (field)
        {
            case "issuer": settings.Issuer = "https://private-auth-value@identity.tests.localhost/"; break;
            case "origin": settings.SpaOrigin = "https://client.tests.localhost/path"; break;
            case "access": settings.AccessTokenLifetime = TimeSpan.Zero; break;
            case "session": settings.SessionLifetime = TimeSpan.MaxValue; break;
            case "code": settings.AuthorizationCodeLifetime = settings.AccessTokenLifetime.Add(TimeSpan.FromSeconds(1)); break;
            case "queue": settings.TokenExchangeQueueLimit = -1; break;
            case "timeout": settings.TokenExchangeTimeout = TimeSpan.MaxValue; break;
            case "body": settings.MaxRequestBodyBytes = 0; break;
            case "window": settings.LoginWindow = TimeSpan.MaxValue; break;
        }
        var environment = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development }).Environment;
        var result = new AuthenticationOptionsValidator(environment).Validate(null, settings);
        Assert.True(result.Failed);
        Assert.All(result.Failures, error => Assert.DoesNotContain("private-auth-value", error));
    }

    [Fact]
    public void DevelopmentUsesPersistedFrameworkCertificatesWhileProductionRequiresExplicitKeys()
    {
        var development = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development }).Environment;
        var production = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production }).Environment;
        Assert.True(new AuthenticationOptionsValidator(development).Validate(null, Valid()).Succeeded);
        Assert.True(new AuthenticationOptionsValidator(production).Validate(null, Valid()).Failed);
    }

    private static AuthenticationOptions Valid() => new()
    {
        Issuer = "https://identity.tests.localhost/",
        SpaOrigin = "https://client.tests.localhost",
        SpaClientId = "test-spa"
    };
}

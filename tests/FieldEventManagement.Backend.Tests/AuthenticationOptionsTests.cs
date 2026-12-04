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

    [Theory]
    [InlineData("relative")]
    [InlineData("http://identity.tests.localhost")]
    [InlineData("https://identity.tests.localhost/path")]
    [InlineData("https://user@identity.tests.localhost/")]
    [InlineData("https://identity.tests.localhost/?query=value")]
    [InlineData("https://identity.tests.localhost/#fragment")]
    public void BothIdentityOriginsRejectAmbiguousAddresses(string address)
    {
        var environment = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development }).Environment;
        foreach (var issuer in new[] { true, false })
        {
            var options = Valid();
            if (issuer) options.Issuer = address; else options.SpaOrigin = address;
            var result = new AuthenticationOptionsValidator(environment).Validate(null, options);
            Assert.True(result.Failed);
            Assert.Contains(issuer ? "Authentication:Issuer" : "Authentication:SpaOrigin", Assert.Single(result.Failures));
        }
    }

    [Theory]
    [InlineData("audience", 0)]
    [InlineData("spa-client", 0)]
    [InlineData("access", -1)]
    [InlineData("session", 600000)]
    [InlineData("code", 0)]
    [InlineData("login-limit", 0)]
    [InlineData("login-window", 0)]
    [InlineData("exchange-timeout", 0)]
    public void IndependentRequiredSettingsAreRejected(string field, double milliseconds)
    {
        var options = Valid();
        switch (field)
        {
            case "audience": options.Audience = " "; break;
            case "spa-client": options.SpaClientId = " "; break;
            case "access": options.AccessTokenLifetime = TimeSpan.FromMilliseconds(milliseconds); break;
            case "session": options.SessionLifetime = TimeSpan.FromMilliseconds(milliseconds); break;
            case "code": options.AuthorizationCodeLifetime = TimeSpan.FromMilliseconds(milliseconds); break;
            case "login-limit": options.LoginPermitLimit = 0; break;
            case "login-window": options.LoginWindow = TimeSpan.FromMilliseconds(milliseconds); break;
            case "exchange-timeout": options.TokenExchangeTimeout = TimeSpan.FromMilliseconds(milliseconds); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
        var environment = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development }).Environment;
        var result = new AuthenticationOptionsValidator(environment).Validate(null, options);
        Assert.True(result.Failed);
        if (field != "access") Assert.Single(result.Failures);
    }

    [Fact]
    public void ProductionRequiresBothCertificatesAndAcceptsPositiveTimerBoundaries()
    {
        var environment = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production }).Environment;
        var validator = new AuthenticationOptionsValidator(environment);
        var options = Valid();
        options.SigningCertificatePath = "signing.pfx";
        Assert.True(validator.Validate(null, options).Failed);
        options.EncryptionCertificatePath = "encryption.pfx"; options.SigningCertificatePath = "";
        Assert.True(validator.Validate(null, options).Failed);
        options.SigningCertificatePath = "signing.pfx";
        options.LoginWindow = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
        options.TokenExchangeTimeout = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
        options.TokenExchangeQueueLimit = 0;
        Assert.True(validator.Validate(null, options).Succeeded);
    }
}

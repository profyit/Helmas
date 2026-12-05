using System.Security.Cryptography;
using System.Text;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Operations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class ApiKeyAuthenticationBoundaryTests
{
    [Theory]
    [InlineData(false, 512, true, true)]
    [InlineData(true, 512, true, true)]
    [InlineData(false, 513, true, false)]
    [InlineData(true, 513, true, false)]
    [InlineData(false, 0, true, false)]
    [InlineData(true, 0, true, false)]
    [InlineData(false, 32, false, false)]
    [InlineData(true, 32, false, false)]
    public async Task BothSchemesEnforceHttpsAndKeyLength(bool operatorKey, int length, bool https, bool expected)
    {
        var key = new string('k', length);
        await using var services = CreateServices(key);
        var context = Context(services, https);
        context.Request.Headers[operatorKey ? "X-Operator-Key" : "X-Api-Key"] = key;
        var result = await context.AuthenticateAsync(operatorKey ? OperatorAuthentication.SchemeName : SourceKeyAuthenticationHandler.SchemeName);
        Assert.Equal(expected, result.Succeeded);
        if (expected)
            Assert.Equal("test-identity", result.Principal!.FindFirst(operatorKey ? System.Security.Claims.ClaimTypes.NameIdentifier : SourceKeyAuthenticationHandler.SourceClaim)!.Value);
        else
            Assert.True(result.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothSchemesRejectMissingAndMultipleHeaders(bool operatorKey)
    {
        const string key = "valid-test-key";
        await using var services = CreateServices(key);
        var scheme = operatorKey ? OperatorAuthentication.SchemeName : SourceKeyAuthenticationHandler.SchemeName;
        var missing = await Context(services, true).AuthenticateAsync(scheme);
        Assert.True(missing.None);
        await using var scope = services.CreateAsyncScope();
        var multiple = Context(scope.ServiceProvider, true);
        multiple.Request.Headers[operatorKey ? "X-Operator-Key" : "X-Api-Key"] = new[] { key, key };
        Assert.True((await multiple.AuthenticateAsync(scheme)).None);
    }

    private static DefaultHttpContext Context(IServiceProvider services, bool https)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Scheme = https ? "https" : "http";
        return context;
    }

    private static ServiceProvider CreateServices(string key)
    {
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        var services = new ServiceCollection().AddLogging();
        services.AddAuthentication()
            .AddScheme<SourceAuthenticationOptions, SourceKeyAuthenticationHandler>(SourceKeyAuthenticationHandler.SchemeName,
                options => options.Sources = [new SourceCredential { SourceId = "test-identity", ApiKeySha256 = digest }])
            .AddScheme<OperatorAuthenticationOptions, OperatorAuthentication>(OperatorAuthentication.SchemeName,
                options => { options.Id = "test-identity"; options.ApiKeySha256 = digest; });
        return services.BuildServiceProvider();
    }
}

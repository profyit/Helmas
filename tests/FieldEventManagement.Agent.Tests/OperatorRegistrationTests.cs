using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Operations;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class OperatorRegistrationTests
{
    [Theory]
    [InlineData(0, 0, false, true)]
    [InlineData(128, 64, false, true)]
    [InlineData(129, 64, false, false)]
    [InlineData(0, 64, false, false)]
    [InlineData(8, 63, false, false)]
    [InlineData(8, 64, true, false)]
    public async Task AuthenticationRegistrationRetainsOperatorCredentialValidation(int idLength, int digestLength, bool nonHex, bool valid)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["OperatorAuthentication:Id"] = new string('o', idLength);
        builder.Configuration["OperatorAuthentication:ApiKeySha256"] = new string(nonHex ? 'z' : 'a', digestLength);
        builder.AddAgentAuthentication();
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptionsMonitor<OperatorAuthenticationOptions>>();
        if (valid)
        {
            var configured = options.Get(OperatorAuthentication.SchemeName);
            Assert.Equal(idLength, configured.Id.Length);
            Assert.Equal(digestLength, configured.ApiKeySha256.Length);
        }
        else
        {
            var error = Assert.Throws<OptionsValidationException>(() => options.Get(OperatorAuthentication.SchemeName));
            Assert.Contains("OperatorAuthentication:ApiKeySha256", error.Message, StringComparison.Ordinal);
        }
    }
}

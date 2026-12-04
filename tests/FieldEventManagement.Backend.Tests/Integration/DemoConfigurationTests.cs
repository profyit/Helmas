using System.Text.Json;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class DemoConfigurationTests(SqlDatabaseFixture fixture) : IClassFixture<SqlDatabaseFixture>
{
    [Theory]
    [InlineData("invalid-email", "email fields")]
    [InlineData("duplicate-email", "email fields")]
    [InlineData("dispatcher-password", "password fields")]
    [InlineData("technician-password", "password fields")]
    [InlineData("second-password", "password fields")]
    [InlineData("agent-secret", "password fields")]
    [InlineData("source-empty", "identifier fields")]
    [InlineData("source-spaces", "identifier fields")]
    [InlineData("source-length", "identifier fields")]
    [InlineData("display-empty", "identifier fields")]
    [InlineData("display-length", "identifier fields")]
    [InlineData("agent-empty", "identifier fields")]
    [InlineData("agent-length", "identifier fields")]
    [InlineData("spa-empty", "identifier fields")]
    [InlineData("spa-length", "identifier fields")]
    [InlineData("same-clients", "identifier fields")]
    public async Task InvalidDemoSettingsCannotPartiallyReseedIdentityOrExposeSecrets(string fault, string expected)
    {
        var settings = JsonSerializer.Deserialize<DemoOptions>(JsonSerializer.Serialize(fixture.Demo))!;
        switch (fault)
        {
            case "invalid-email": settings.DispatcherEmail = "invalid"; break;
            case "duplicate-email": settings.TechnicianEmail = settings.DispatcherEmail.ToUpperInvariant(); break;
            case "dispatcher-password": settings.DispatcherPassword = " "; break;
            case "technician-password": settings.TechnicianPassword = " "; break;
            case "second-password": settings.SecondTechnicianPassword = " "; break;
            case "agent-secret": settings.AgentClientSecret = " "; break;
            case "source-empty": settings.SourceId = " "; break;
            case "source-spaces": settings.SourceId = " source "; break;
            case "source-length": settings.SourceId = new string('x', FieldEventManagement.Contracts.IngestionLimits.SourceId + 1); break;
            case "display-empty": settings.SourceDisplayName = " "; break;
            case "display-length": settings.SourceDisplayName = new string('x', FieldEventManagement.Contracts.IngestionLimits.Title + 1); break;
            case "agent-empty": settings.AgentClientId = " "; break;
            case "agent-length": settings.AgentClientId = new string('x', StorageLimits.ClientId + 1); break;
            case "spa-empty": settings.SpaClientId = " "; break;
            case "spa-length": settings.SpaClientId = new string('x', StorageLimits.ClientId + 1); break;
            case "same-clients": settings.SpaClientId = settings.AgentClientId; break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }
        await RejectAsync(settings, expected);
    }

    [Theory]
    [InlineData("relative")]
    [InlineData("http://client.tests.localhost/auth/callback")]
    [InlineData("https://private-user@client.tests.localhost/auth/callback")]
    [InlineData("https://client.tests.localhost/auth/callback?query=value")]
    [InlineData("https://client.tests.localhost/auth/callback#fragment")]
    public async Task BothRedirectAddressesRejectUnsafeForms(string uri)
    {
        foreach (var login in new[] { true, false })
        {
            var settings = JsonSerializer.Deserialize<DemoOptions>(JsonSerializer.Serialize(fixture.Demo))!;
            if (login) settings.SpaRedirectUri = uri; else settings.SpaPostLogoutRedirectUri = uri;
            await RejectAsync(settings, "redirect fields");
        }
    }

    [Fact]
    public async Task DisabledDemoRequiresNoSeedCredentialsAndPreservesExistingAccounts()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var seeder = ActivatorUtilities.CreateInstance<DemoDataSeeder>(scope.ServiceProvider, Options.Create(new DemoOptions()));
        await seeder.SeedAsync(CancellationToken.None);
        await using var database = fixture.CreateContext();
        Assert.Equal(3, await database.Users.CountAsync(CancellationToken.None));
        Assert.Single(await database.AgentSourceGrants.ToArrayAsync(CancellationToken.None));
    }

    private async Task RejectAsync(DemoOptions settings, string expected)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var seeder = ActivatorUtilities.CreateInstance<DemoDataSeeder>(scope.ServiceProvider, Options.Create(settings));
        await using var before = fixture.CreateContext();
        var hashes = await before.Users.AsNoTracking().OrderBy(user => user.Id).Select(user => user.PasswordHash).ToArrayAsync(CancellationToken.None);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(CancellationToken.None));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(fixture.Demo.AgentClientSecret, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(fixture.Demo.DispatcherPassword, error.Message, StringComparison.Ordinal);
        await using var after = fixture.CreateContext();
        Assert.Equal(hashes, await after.Users.AsNoTracking().OrderBy(user => user.Id).Select(user => user.PasswordHash).ToArrayAsync(CancellationToken.None));
        Assert.Single(await after.AgentSourceGrants.ToArrayAsync(CancellationToken.None));
    }
}

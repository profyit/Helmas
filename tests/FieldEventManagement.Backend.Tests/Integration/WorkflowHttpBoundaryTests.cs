using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class WorkflowHttpBoundaryTests(SqlAuthenticationFixture fixture) : IClassFixture<SqlAuthenticationFixture>
{
    [Theory]
    [InlineData("invalid", HttpStatusCode.BadRequest, "WorkflowInvalid")]
    [InlineData("missing", HttpStatusCode.NotFound, "WorkflowNotFound")]
    [InlineData("hidden", HttpStatusCode.NotFound, "WorkflowNotFound")]
    [InlineData("forbidden", HttpStatusCode.Forbidden, "WorkflowForbidden")]
    [InlineData("stale", HttpStatusCode.Conflict, "WorkflowConflict")]
    [InlineData("transition", HttpStatusCode.Conflict, "WorkflowConflict")]
    public async Task ProductionCommandRouteReturnsSafeProblemAndPersistsNoPartialWork(string fault, HttpStatusCode expectedStatus, string expectedCode)
    {
        var technician = fault is "hidden" or "forbidden";
        using var client = await HumanAsync(technician);
        var value = await SeedAsync(assigned: fault == "forbidden");
        var target = fault == "missing" ? Guid.CreateVersion7() : value.Id;
        var command = new EventCommand(Guid.NewGuid(), Convert.ToBase64String(value.RowVersion), EventCommandKind.AddComment, Text: "Must not persist");
        command = fault switch
        {
            "invalid" => command with { OperationId = Guid.Empty },
            "stale" => command with { ExpectedVersion = Convert.ToBase64String(new byte[8]) },
            "forbidden" => command with { Kind = EventCommandKind.ChangePriority, Priority = EventPriority.High, Text = null },
            "transition" => command with { Kind = EventCommandKind.Transition, Trigger = EventTrigger.Start, Text = null },
            _ => command
        };
        var beforeRevision = value.Revision;
        var beforeHistory = value.History.Count;
        using var response = await client.PostAsJsonAsync($"/api/v1/events/{target}/commands", command, CancellationToken.None);
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        Assert.Equal((int)expectedStatus, problem.GetProperty("status").GetInt32());
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
        Assert.False(problem.TryGetProperty("stackTrace", out _));
        Assert.DoesNotContain("Must not persist", problem.GetRawText());
        await using var database = fixture.Database.CreateContext();
        var stored = await database.Events.AsNoTracking().SingleAsync(row => row.Id == value.Id, CancellationToken.None);
        Assert.Equal(beforeRevision, stored.Revision);
        Assert.Equal(value.RowVersion, stored.RowVersion);
        Assert.Equal(beforeHistory, await database.EventHistory.CountAsync(row => row.EventId == value.Id, CancellationToken.None));
        Assert.False(await database.EventComments.AnyAsync(row => row.EventId == value.Id, CancellationToken.None));
        Assert.False(await database.CommandReceipts.AnyAsync(row => row.OperationId == command.OperationId, CancellationToken.None));
    }

    [Fact]
    public async Task SuccessfulCommandReplaysItsHttpResponseAndCommitsOneCommentHistoryAndReceipt()
    {
        using var client = await HumanAsync();
        var value = await SeedAsync();
        var command = new EventCommand(Guid.NewGuid(), Convert.ToBase64String(value.RowVersion), EventCommandKind.AddComment, Text: "Reviewed on site");
        using var response = await client.PostAsJsonAsync($"/api/v1/events/{value.Id}/commands", command, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CommandResponse>(CancellationToken.None);
        Assert.NotNull(created);
        Assert.Equal(value.Id, created.EventId);
        Assert.NotNull(created.ResultId);
        using var replay = await client.PostAsJsonAsync($"/api/v1/events/{value.Id}/commands", command, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(created, await replay.Content.ReadFromJsonAsync<CommandResponse>(CancellationToken.None));
        await using var database = fixture.Database.CreateContext();
        var comment = Assert.Single(await database.EventComments.Where(row => row.EventId == value.Id).ToArrayAsync(CancellationToken.None));
        Assert.Equal(created.ResultId, comment.Id);
        Assert.Equal("Reviewed on site", comment.Text);
        Assert.Equal(value.History.Count + 1, await database.EventHistory.CountAsync(row => row.EventId == value.Id, CancellationToken.None));
        Assert.Single(await database.CommandReceipts.Where(row => row.OperationId == command.OperationId).ToArrayAsync(CancellationToken.None));
    }

    [Fact]
    public async Task EnabledAuthenticatedHumanWithoutBusinessRoleCannotSubmitCommands()
    {
        var password = $"Aa1!{Guid.NewGuid():N}";
        var email = $"no-role-{Guid.NewGuid():N}@tests.localhost";
        await using (var scope = fixture.Database.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var result = await users.CreateAsync(new AppUser { UserName = email, Email = email, IsEnabled = true }, password);
            Assert.True(result.Succeeded);
        }
        using var client = fixture.Browser();
        await SqlAuthenticationFixture.LoginAsync(client, email, password);
        var code = await fixture.CodeAsync(client);
        using var tokenResponse = await fixture.RedeemAsync(client, code);
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var tokens = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.GetProperty("access_token").GetString());
        var value = await SeedAsync();
        var command = new EventCommand(Guid.NewGuid(), Convert.ToBase64String(value.RowVersion), EventCommandKind.AddComment, Text: "Forbidden comment");
        using var response = await client.PostAsJsonAsync($"/api/v1/events/{value.Id}/commands", command, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var database = fixture.Database.CreateContext();
        Assert.False(await database.EventComments.AnyAsync(row => row.EventId == value.Id, CancellationToken.None));
    }

    private async Task<HttpClient> HumanAsync(bool technician = false)
    {
        var client = fixture.Browser();
        var token = await fixture.HumanTokensAsync(client, technician);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.GetProperty("access_token").GetString());
        return client;
    }
    private async Task<FieldEvent> SeedAsync(bool assigned = false)
    {
        await using var database = fixture.Database.CreateContext();
        var value = FieldEvent.Create(new(Guid.CreateVersion7(), fixture.Database.Demo.SourceId, Guid.NewGuid().ToString(), new string('a', 64), fixture.Database.Demo.AgentClientId),
            new("alarm", "HTTP workflow boundary", null, null, null, null, EventPriority.Normal, new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero)), TimeProvider.System);
        if (assigned)
        {
            var dispatcher = await database.Users.SingleAsync(user => user.Email == fixture.Database.Demo.DispatcherEmail, CancellationToken.None);
            var technician = await database.Users.SingleAsync(user => user.Email == fixture.Database.Demo.TechnicianEmail, CancellationToken.None);
            value.Assign(new(new(dispatcher.Id, ActorRole.Dispatcher, true), TimeProvider.System), technician.Id, true);
        }
        database.Events.Add(value);
        await database.SaveChangesAsync(CancellationToken.None);
        return value;
    }
}

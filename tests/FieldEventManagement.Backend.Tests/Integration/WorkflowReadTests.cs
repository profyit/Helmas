using System.Net;
using System.Net.Http.Json;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Events;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class WorkflowReadTests(SqlAuthenticationFixture fixture) : IClassFixture<SqlAuthenticationFixture>
{
    [Theory]
    [InlineData("/api/v1/available-events?skip=-1", true)]
    [InlineData("/api/v1/available-events?take=0", true)]
    [InlineData("/api/v1/technicians?take=0", false)]
    [InlineData("/api/v1/assignment-requests?skip=-1", false)]
    [InlineData("/api/v1/assignment-requests?status=99", false)]
    [InlineData("/api/v1/events/summary?take=0", false)]
    [InlineData("/api/v1/notifications?skip=-1", false)]
    public async Task ReadRoutesRejectInvalidPaginationAndUndefinedRequestStates(string path, bool technician)
    {
        using var client = await HumanAsync(technician);
        using var response = await client.GetAsync(path, CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AvailableSearchRejectsOversizedTextAndFiltersActualRows()
    {
        var marker = Guid.NewGuid().ToString("N");
        Guid id;
        await using (var database = fixture.Database.CreateContext())
        {
            var value = FieldEvent.Create(new(Guid.CreateVersion7(), fixture.Database.Demo.SourceId, marker, new string('a', 64), "agent"),
                new("search-test", marker, null, null, null, null, EventPriority.Normal, DateTimeOffset.Parse("2026-12-05T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture)), TimeProvider.System);
            id = value.Id;
            database.Events.Add(value);
            await database.SaveChangesAsync(CancellationToken.None);
        }
        using var client = await HumanAsync(true);
        var result = await client.GetFromJsonAsync<AvailablePage>($"/api/v1/available-events?search={marker}", CancellationToken.None);
        Assert.Equal(id, Assert.Single(result!.Items).Id);
        using var rejected = await client.GetAsync("/api/v1/available-events?search=" + new string('x', FieldEventManagement.Contracts.IngestionLimits.Title + 1), CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task HistoryAndCommentRoutesRejectInvalidPagesBeforeReading()
    {
        using var client = await HumanAsync();
        foreach (var path in new[] { $"/api/v1/events/{Guid.NewGuid()}/history?skip=-1", $"/api/v1/events/{Guid.NewGuid()}/comments?take=0" })
        {
            using var response = await client.GetAsync(path, CancellationToken.None);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
    [Fact]
    public async Task AggregatesCoverAllMatchingPagesAndRejectUnapprovedFilters()
    {
        var type = Guid.NewGuid().ToString("N");
        await using (var database = fixture.Database.CreateContext())
        {
            for (var index = 0; index < 31; index++) database.Events.Add(NewEvent(type, index < 11 ? EventPriority.Critical : EventPriority.Normal));
            await database.SaveChangesAsync(CancellationToken.None);
        }
        using var dispatcher = await HumanAsync();
        var page = await dispatcher.GetFromJsonAsync<EventPage>($"/api/v1/events?type={type}&take=10&skip=10", CancellationToken.None);
        var summary = await dispatcher.GetFromJsonAsync<SummaryCounts>($"/api/v1/events/summary?type={type}&take=1&skip=30&sort=Title", CancellationToken.None);
        Assert.Equal(10, page!.Items.Length); Assert.Equal(31, page.Total);
        Assert.Equal(31, summary!.Total); Assert.Equal(11, summary.Critical); Assert.Equal(20, summary.Normal);
        Assert.NotEqual(default, summary.AsOfUtc);
        var critical = await dispatcher.GetFromJsonAsync<SummaryCounts>($"/api/v1/events/summary?type={type}&priority=Critical&status=Active", CancellationToken.None);
        Assert.Equal(11, critical!.Total);
        // Enum query parameters accept the numeric contract values as well as their names.
        foreach (var query in new[] { "status=7", "priority=4", "sort=3" })
        {
            using var accepted = await dispatcher.GetAsync("/api/v1/events?" + query, CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }
        foreach (var query in new[] { "status=Unknown", "status=0", "priority=99", "sort=description", "take=101", "skip=-1" })
        {
            using var response = await dispatcher.GetAsync("/api/v1/events?" + query, CancellationToken.None);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task AvailableSummaryRequestsAndReassignmentEnforceCurrentResourceAccess()
    {
        Guid id; string technicianId; string secondId;
        await using (var database = fixture.Database.CreateContext())
        {
            var value = NewEvent(Guid.NewGuid().ToString("N"), EventPriority.Critical); id = value.Id;
            database.Events.Add(value); await database.SaveChangesAsync(CancellationToken.None);
            technicianId = (await database.Users.SingleAsync(user => user.Email == fixture.Database.Demo.TechnicianEmail, CancellationToken.None)).Id;
            secondId = (await database.Users.SingleAsync(user => user.Email == fixture.Database.Demo.SecondTechnicianEmail, CancellationToken.None)).Id;
        }
        using var dispatcher = await HumanAsync(); using var technician = await HumanAsync(true);
        using var privateRead = await technician.GetAsync($"/api/v1/events/{id}", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, privateRead.StatusCode);
        var available = await technician.GetFromJsonAsync<AvailablePage>("/api/v1/available-events?take=100", CancellationToken.None);
        Assert.Contains(available!.Items, item => item.Id == id && item.AllowedActions.Contains(EventAction.RequestCreated));
        var raw = await technician.GetStringAsync("/api/v1/available-events?take=100", CancellationToken.None);
        Assert.DoesNotContain("Private description", raw); Assert.DoesNotContain("Private location", raw);
        var request = await SubmitAsync(technician, id, new(EventCommandKind.CreateRequest));
        var mine = await technician.GetFromJsonAsync<RequestPage>($"/api/v1/assignment-requests?eventId={id}", CancellationToken.None);
        Assert.Single(mine!.Items); Assert.Equal(technicianId, mine.Items[0].TechnicianId);
        Assert.Equal(request.ResultId, mine.Items[0].Id);
        var pending = await dispatcher.GetFromJsonAsync<RequestPage>($"/api/v1/assignment-requests?eventId={id}&status={(int)AssignmentRequestStatus.Pending}", CancellationToken.None);
        var pendingRequest = Assert.Single(pending!.Items);
        Assert.Equal(request.ResultId, pendingRequest.Id);
        Assert.Contains(EventAction.RequestApproved, pendingRequest.AllowedActions);
        Assert.Contains(EventAction.RequestRejected, pendingRequest.AllowedActions);
        var allPending = await dispatcher.GetFromJsonAsync<RequestPage>($"/api/v1/assignment-requests?status={(int)AssignmentRequestStatus.Pending}&take=100", CancellationToken.None);
        Assert.Contains(allPending!.Items, value => value.Id == request.ResultId);
        await SubmitAsync(dispatcher, id, new(EventCommandKind.Assign, Technician: technicianId));
        var own = await technician.GetFromJsonAsync<EventDetail>($"/api/v1/events/{id}", CancellationToken.None);
        Assert.Equal("Private description", own!.Description);
        await SubmitAsync(technician, id, new(EventCommandKind.AddComment, Text: "Immutable comment"));
        var comments = await technician.GetFromJsonAsync<CommentPage>($"/api/v1/events/{id}/comments", CancellationToken.None);
        Assert.Equal(fixture.Database.Demo.TechnicianEmail, Assert.Single(comments!.Items).AuthorName);
        var history = await technician.GetFromJsonAsync<HistoryPage>($"/api/v1/events/{id}/history", CancellationToken.None);
        Assert.Contains(history!.Items, entry => entry.ActorName == fixture.Database.Demo.DispatcherEmail);
        await SubmitAsync(dispatcher, id, new(EventCommandKind.Reassign, Technician: secondId));
        foreach (var suffix in new[] { "", "/history", "/comments" })
        {
            using var denied = await technician.GetAsync($"/api/v1/events/{id}{suffix}", CancellationToken.None);
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }
        var ownList = await technician.GetFromJsonAsync<EventPage>("/api/v1/events", CancellationToken.None);
        Assert.DoesNotContain(ownList!.Items, item => item.Id == id);
        var inbox = await technician.GetFromJsonAsync<InboxPage>("/api/v1/notifications?take=100", CancellationToken.None);
        Assert.All(inbox!.Items, item => Assert.Null(item.EventId));
        var requests = await technician.GetFromJsonAsync<RequestPage>($"/api/v1/assignment-requests?eventId={id}", CancellationToken.None);
        Assert.Equal(AssignmentRequestStatus.Rejected, Assert.Single(requests!.Items).Status);
        var decided = await dispatcher.GetFromJsonAsync<RequestPage>($"/api/v1/assignment-requests?eventId={id}&status={(int)AssignmentRequestStatus.Rejected}", CancellationToken.None);
        Assert.Empty(Assert.Single(decided!.Items).AllowedActions);
        var workloads = await dispatcher.GetFromJsonAsync<TechnicianPage>("/api/v1/technicians", CancellationToken.None);
        Assert.Contains(workloads!.Items, item => item.Id == secondId && item.ActiveWorkload >= 1 && !item.Online);
    }
    [Theory]
    [InlineData(EventSort.Priority, false)]
    [InlineData(EventSort.Priority, true)]
    [InlineData(EventSort.Title, false)]
    [InlineData(EventSort.Title, true)]
    [InlineData(EventSort.Status, false)]
    [InlineData(EventSort.Status, true)]
    [InlineData(EventSort.UpdatedAtUtc, false)]
    [InlineData(EventSort.UpdatedAtUtc, true)]
    [InlineData(EventSort.ReceivedAtUtc, false)]
    [InlineData(EventSort.ReceivedAtUtc, true)]
    public async Task PublishedSortsAndDirectionAreAppliedByTheSqlBackedReadEndpoint(EventSort sort, bool descending)
    {
        var type = Guid.NewGuid().ToString("N");
        var before = new ReadClock(DateTimeOffset.Parse("2026-12-04T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var after = new ReadClock(before.GetUtcNow().AddHours(1));
        FieldEvent Create(string title, EventPriority priority, TimeProvider clock) => FieldEvent.Create(
            new(Guid.CreateVersion7(), fixture.Database.Demo.SourceId, Guid.NewGuid().ToString(), new string('a', 64), fixture.Database.Demo.AgentClientId),
            new(type, title, null, null, null, null, priority, before.GetUtcNow()), clock);
        var first = Create("Alpha alarm", EventPriority.Low, before);
        var second = Create("Zulu alarm", EventPriority.High, after);
        await using (var database = fixture.Database.CreateContext())
        {
            var dispatcher = await database.Users.SingleAsync(user => user.Email == fixture.Database.Demo.DispatcherEmail, CancellationToken.None);
            var technician = await database.Users.SingleAsync(user => user.Email == fixture.Database.Demo.TechnicianEmail, CancellationToken.None);
            second.Assign(new(new(dispatcher.Id, ActorRole.Dispatcher, true), after), technician.Id, true);
            database.Events.AddRange(first, second); await database.SaveChangesAsync(CancellationToken.None);
        }
        using var client = await HumanAsync();
        var page = await client.GetFromJsonAsync<EventPage>($"/api/v1/events?type={type}&sort={sort}&descending={descending}", CancellationToken.None);
        Assert.NotNull(page);
        Assert.Equal(2, page.Total);
        Assert.Equal(descending ? new[] { second.Id, first.Id } : [first.Id, second.Id], page.Items.Select(value => value.Id));
    }

    private sealed class ReadClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private FieldEvent NewEvent(string type, EventPriority priority) => FieldEvent.Create(
        new(Guid.CreateVersion7(), fixture.Database.Demo.SourceId, Guid.NewGuid().ToString(), new string('a', 64), fixture.Database.Demo.AgentClientId),
        new(type, "Read gate event", "Private description", "Private location", null, null, priority,
            DateTimeOffset.Parse("2026-11-27T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture)), TimeProvider.System);
    private async Task<HttpClient> HumanAsync(bool technician = false)
    {
        var browser = fixture.Browser(); var token = await fixture.HumanTokensAsync(browser, technician);
        browser.DefaultRequestHeaders.Authorization = new("Bearer", token.GetProperty("access_token").GetString()); return browser;
    }
    private async Task<CommandResponse> SubmitAsync(HttpClient client, Guid id, CommandInput input)
    {
        await using var database = fixture.Database.CreateContext();
        var version = (await database.Events.AsNoTracking().SingleAsync(value => value.Id == id, CancellationToken.None)).RowVersion;
        using var response = await client.PostAsJsonAsync($"/api/v1/events/{id}/commands",
            new EventCommand(Guid.NewGuid(), Convert.ToBase64String(version), input.Kind, TechnicianId: input.Technician, Text: input.Text), CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CommandResponse>(CancellationToken.None))!;
    }
}

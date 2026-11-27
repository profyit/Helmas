using Microsoft.AspNetCore.Authorization;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Authentication;

public static class AuthPolicies
{
    public const string Human = "human";
    public const string Dispatcher = "dispatcher";
    public const string Technician = "technician";
    public const string Machine = "machine";
    public const string HumanScope = "events.api";
    public const string IngestScope = "events.ingest";
}

public sealed class HumanSessionRequirement : IAuthorizationRequirement;

public sealed class HumanSessionHandler(HumanSessions sessions) : AuthorizationHandler<HumanSessionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, HumanSessionRequirement requirement)
    {
        var cancellationToken = context.Resource is HttpContext http ? http.RequestAborted : CancellationToken.None;
        if (context.User.HasScope(AuthPolicies.HumanScope)
            && await sessions.FindEligibleAsync(context.User, cancellationToken) is not null) context.Succeed(requirement);
    }
}

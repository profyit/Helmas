using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Ingestion;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed class HubOriginMiddleware(RequestDelegate next)
{
    public const string HubPath = "/hubs/events";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(HubPath) && context.Request.Headers.TryGetValue("Origin", out var origin)
            && !context.RequestServices.GetRequiredService<IOptions<BackendOptions>>().Value.AllowedOrigins.Contains(origin.ToString(), StringComparer.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next(context);
    }
}

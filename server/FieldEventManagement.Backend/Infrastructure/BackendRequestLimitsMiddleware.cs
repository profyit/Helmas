using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Ingestion;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed class BackendRequestLimitsMiddleware(RequestDelegate next)
{
    private const string ConnectPath = "/connect";
    private const string AccountPath = "/api/v1/account";
    private const string IngestionPath = "/api/v1/ingestion";
    private const string EventsPath = "/api/v1/events";
    private const string PushPath = "/api/v1/push";

    public async Task InvokeAsync(HttpContext context)
    {
        if (MaximumBodyBytes(context) is { } maximum)
        {
            if (ExceedsLimit(context.Request, maximum))
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return;
            }
            ApplyServerLimit(context, maximum);
        }
        await next(context);
    }

    private static void ApplyServerLimit(HttpContext context, long maximum)
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = maximum;
    }

    private static long? MaximumBodyBytes(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments(IngestionPath) || path.StartsWithSegments(EventsPath))
            return context.RequestServices.GetRequiredService<IOptions<IngestionOptions>>().Value.MaxBodyBytes;
        if (IsAuthenticationRequest(path))
            return context.RequestServices.GetRequiredService<IOptions<FieldEventManagement.Backend.Authentication.AuthenticationOptions>>().Value.MaxRequestBodyBytes;
        return null;
    }

    private static bool IsAuthenticationRequest(PathString path) => path.StartsWithSegments(ConnectPath)
        || path.StartsWithSegments(AccountPath) || path.StartsWithSegments(PushPath);
    private static bool ExceedsLimit(HttpRequest request, long maximum) => request.ContentLength > maximum;
}

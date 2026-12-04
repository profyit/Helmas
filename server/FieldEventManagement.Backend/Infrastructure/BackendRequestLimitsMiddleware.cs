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
        var path = context.Request.Path;
        var limited = path.StartsWithSegments(IngestionPath) || path.StartsWithSegments(EventsPath);
        if (path.StartsWithSegments(ConnectPath) || path.StartsWithSegments(AccountPath) || limited || path.StartsWithSegments(PushPath))
        {
            var maximum = limited
                ? context.RequestServices.GetRequiredService<IOptions<IngestionOptions>>().Value.MaxBodyBytes
                : context.RequestServices.GetRequiredService<IOptions<FieldEventManagement.Backend.Authentication.AuthenticationOptions>>().Value.MaxRequestBodyBytes;
            if (context.Request.ContentLength > maximum)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return;
            }
            var feature = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
            if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = maximum;
        }
        await next(context);
    }
}

using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Infrastructure;

public sealed class SourceRequestLimitsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api/v1/source"))
        {
            var maximum = context.RequestServices.GetRequiredService<IOptions<DeliveryOptions>>().Value.MaxBodyBytes;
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

using FieldEventManagement.Backend.Features.Push;

namespace FieldEventManagement.Backend.Infrastructure;

public static class BrowserAccessRegistration
{
    public static void UseBrowserSecurityHeaders(this WebApplication app) => app.Use(async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        await next(context);
    });

    public static void AddBrowserAccess(this WebApplicationBuilder builder) =>
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            var settings = builder.Configuration.GetSection(BackendOptions.SectionName).Get<BackendOptions>();
            policy.WithOrigins(settings?.AllowedOrigins ?? []).AllowAnyHeader().AllowAnyMethod().AllowCredentials()
                .WithExposedHeaders(PushSubscriptions.UnsubscribeAllowedHeader);
        }));
}

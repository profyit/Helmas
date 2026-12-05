using Microsoft.AspNetCore.DataProtection;

namespace FieldEventManagement.Backend.Infrastructure;

/// <summary>Optional static client hosting for the standalone bundle; ordinary API hosting is unchanged.</summary>
public static class StandaloneClientHosting
{
    private static readonly string[] ApiPrefixes = ["api", "connect", "hubs", "health", ".well-known"];

    public static void AddStandaloneProtection(this WebApplicationBuilder builder)
    {
        var directory = builder.Configuration["Standalone:DataDirectory"];
        if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("Standalone:DataDirectory is required.");
        var protection = builder.Services.AddDataProtection().SetApplicationName("HelmasStandalonePoc")
            .PersistKeysToFileSystem(new DirectoryInfo(directory));
        if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi();
    }

    public static void UseStandaloneClientFiles(this WebApplication app)
    {
        if (!File.Exists(Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html")))
            throw new InvalidOperationException("The standalone Angular build is missing from wwwroot.");
        app.UseDefaultFiles();
        app.UseStaticFiles(ClientFiles());
    }

    public static void MapStandaloneClient(this WebApplication app)
    {
        foreach (var prefix in ApiPrefixes)
            app.MapFallback("/" + prefix + "/{*path}", () => Results.NotFound()).AllowAnonymous();
        app.MapFallbackToFile("index.html", ClientFiles()).AllowAnonymous();
    }

    private static StaticFileOptions ClientFiles() => new()
    {
        OnPrepareResponse = context =>
        {
            var headers = context.Context.Response.Headers;
            headers.CacheControl = "no-cache";
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            // Same Angular/Beasties inline runtime hash as client/security-headers.conf.
            headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self' 'sha256-LMY6wYoFV9I4wWzxaq1N/dTpl4iurQktw706UCHK3vM='; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self' wss://" + context.Context.Request.Host.ToUriComponent() + "; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
        }
    };
}

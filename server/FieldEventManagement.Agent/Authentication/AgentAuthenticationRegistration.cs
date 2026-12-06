using System.Threading.RateLimiting;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Grpc.Health.V1;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Client;

namespace FieldEventManagement.Agent.Authentication;

public static class AgentAuthenticationRegistration
{
    public const string BackendClientName = "Backend";
    public const string SourceRateLimitPolicy = "sources";
    public static void AddAgentAuthentication(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton(TimeProvider.System);
        AddMachineClient(services);
        AddBackendTransports(services);
        AddSourceAuthentication(builder);
        AddSourceAuthorization(services);
        AddOperatorAuthentication(builder);
    }

    private static void AddOperatorAuthentication(WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication().AddScheme<OperatorAuthenticationOptions, OperatorAuthentication>(OperatorAuthentication.SchemeName,
            options => builder.Configuration.GetSection("OperatorAuthentication").Bind(options));
        builder.Services.AddOptions<OperatorAuthenticationOptions>(OperatorAuthentication.SchemeName)
            .Validate(value => value.ApiKeySha256.Length == 0 || ValidOperatorCredential(value),
                "OperatorAuthentication:ApiKeySha256 requires an operator ID and SHA-256 digest, or an empty digest to disable access.")
            .ValidateOnStart();
        builder.Services.AddAuthorizationBuilder().AddPolicy(OperatorAuthentication.PolicyName, policy =>
            policy.AddAuthenticationSchemes(OperatorAuthentication.SchemeName).RequireAuthenticatedUser());
    }

    private static bool ValidOperatorCredential(OperatorAuthenticationOptions value) =>
        value.ApiKeySha256.Length == IngestionLimits.Hash && value.ApiKeySha256.All(char.IsAsciiHexDigit)
        && !string.IsNullOrWhiteSpace(value.Id) && value.Id.Length <= MaximumOperatorIdCharacters;

    private const int MaximumOperatorIdCharacters = AgentStorageLimits.Actor;

    private static void AddMachineClient(IServiceCollection services)
    {
        AddMachineOptions(services);
        AddOpenIddictClient(services);
    }

    private static void AddMachineOptions(IServiceCollection services)
    {
        services.AddOptions<MachineAuthenticationOptions>().BindConfiguration("MachineAuthentication")
            .Validate(settings => ValidIssuer(settings.Issuer), "MachineAuthentication:Issuer must be an HTTPS origin.")
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.ClientId) && !string.IsNullOrWhiteSpace(settings.ClientSecret),
                "MachineAuthentication client credential fields are required.")
            .Validate(settings => settings.RenewalSkew > TimeSpan.Zero, "MachineAuthentication:RenewalSkew must be positive.").ValidateOnStart();
    }

    private static bool ValidIssuer(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.AbsolutePath == "/" && HasNoExtras(uri);

    private static bool HasNoExtras(Uri uri) => uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;

    private static void AddOpenIddictClient(IServiceCollection services)
    {
        services.AddOpenIddict().AddClient(options =>
        {
            options.AllowClientCredentialsFlow().DisableTokenStorage();
            options.UseSystemNetHttp().ConfigureHttpClientHandler(handler => handler.AllowAutoRedirect = false);
        });
        services.AddOptions<OpenIddictClientOptions>().Configure<IOptions<MachineAuthenticationOptions>, IOptions<DeliveryOptions>>((options, machine, delivery) =>
        {
            var settings = machine.Value;
            var backend = delivery.Value;
            options.Registrations.Add(new OpenIddictClientRegistration
            {
                Issuer = new Uri(settings.Issuer),
                ClientId = settings.ClientId,
                ClientSecret = settings.ClientSecret,
                Configuration = new OpenIddictConfiguration
                {
                    Issuer = new Uri(settings.Issuer),
                    TokenEndpoint = new Uri(new Uri(backend.BackendUrl), "/connect/token"),
                    TokenEndpointAuthMethodsSupported = { OpenIddictConstants.ClientAuthenticationMethods.ClientSecretPost },
                    GrantTypesSupported = { OpenIddictConstants.GrantTypes.ClientCredentials }
                }
            });
        });
    }

    private static void AddBackendTransports(IServiceCollection services)
    {
        services.AddSingleton<MachineTokenCache>();
        services.AddTransient<MachineBearerHandler>();
        services.AddHttpClient(BackendClientName, (provider, client) =>
        {
            var settings = provider.GetRequiredService<IOptions<DeliveryOptions>>().Value;
            client.BaseAddress = new Uri(settings.BackendUrl);
            client.Timeout = settings.Timeout;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<MachineBearerHandler>();
        services.AddGrpcClient<Grpc.Health.V1.Health.HealthClient>((provider, options) => options.Address =
            new Uri(provider.GetRequiredService<IOptions<DeliveryOptions>>().Value.BackendUrl))
            .AddCallCredentials(async (context, metadata, provider) => metadata.Add("Authorization", "Bearer " +
                await provider.GetRequiredService<MachineTokenCache>().GetAsync(context.CancellationToken)));
    }

    private static void AddSourceAuthentication(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddAuthentication(SourceKeyAuthenticationHandler.SchemeName)
            .AddScheme<SourceAuthenticationOptions, SourceKeyAuthenticationHandler>(SourceKeyAuthenticationHandler.SchemeName,
                options => builder.Configuration.GetSection("SourceAuthentication").Bind(options));
        services.AddOptions<SourceAuthenticationOptions>(SourceKeyAuthenticationHandler.SchemeName)
            .Validate(ValidSources,
                "SourceAuthentication source IDs and SHA-256 digests must be valid and unique.")
            .Validate(settings => settings.PermitLimit > 0 && settings.Window > TimeSpan.Zero, "SourceAuthentication rate limits must be positive.")
            .ValidateOnStart();
    }

    private static bool ValidSources(SourceAuthenticationOptions settings) => settings.Sources.All(ValidSource) && UniqueSources(settings);

    private static bool UniqueSources(SourceAuthenticationOptions settings) =>
        settings.Sources.Select(source => source.SourceId).Distinct(StringComparer.Ordinal).Count() == settings.Sources.Count
        && settings.Sources.Select(source => source.ApiKeySha256).Distinct(StringComparer.OrdinalIgnoreCase).Count() == settings.Sources.Count;

    private static bool ValidSource(SourceCredential source) => !string.IsNullOrWhiteSpace(source.SourceId)
        && source.SourceId == source.SourceId.Trim() && source.SourceId.Length <= IngestionLimits.SourceId && ValidDigest(source.ApiKeySha256);

    private static bool ValidDigest(string value) => !string.IsNullOrWhiteSpace(value)
        && value.Length == IngestionLimits.Hash && value.All(char.IsAsciiHexDigit);

    private static void AddSourceAuthorization(IServiceCollection services)
    {
        services.AddAuthorizationBuilder().SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().Build());
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(SourceRateLimitPolicy, context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptionsMonitor<SourceAuthenticationOptions>>()
                    .Get(SourceKeyAuthenticationHandler.SchemeName);
                return RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirst(SourceKeyAuthenticationHandler.SourceClaim)?.Value
                    ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                    { PermitLimit = settings.PermitLimit, Window = settings.Window, QueueLimit = 0 });
            });
        });
    }
}

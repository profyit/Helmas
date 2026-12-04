using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FieldEventManagement.Contracts.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Compatibility")]
public sealed class GrpcTlsCompatibilityTests
{
    [Theory]
    [InlineData(CertificateScenario.Valid, true)]
    [InlineData(CertificateScenario.Untrusted, true)]
    [InlineData(CertificateScenario.Expired, true)]
    [InlineData(CertificateScenario.WrongHostname, true)]
    [InlineData(CertificateScenario.Valid, false)]
    [InlineData(CertificateScenario.Untrusted, false)]
    [InlineData(CertificateScenario.Expired, false)]
    [InlineData(CertificateScenario.WrongHostname, false)]
    public async Task HttpsAndGrpcValidateCertificateTrustNameAndExpiry(CertificateScenario scenario, bool useGrpc)
    {
        using var serverCertificate = CreateCertificate(scenario == CertificateScenario.Expired,
            scenario == CertificateScenario.WrongHostname ? "other.invalid" : "localhost");
        using var unrelatedCertificate = CreateCertificate();
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["AllowedHosts"] = "localhost";
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, endpoint =>
        {
            endpoint.Protocols = HttpProtocols.Http1AndHttp2;
            endpoint.UseHttps(serverCertificate);
        }));
        builder.Services.AddGrpc();
        await using var app = builder.Build();
        app.MapGrpcService<TransportProbe>();
        app.MapGet("/tls-probe", () => TypedResults.Ok("connected"));
        await app.StartAsync(CancellationToken.None);
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
            ?? throw new InvalidOperationException("Kestrel did not publish its listening address.");
        var boundAddress = addresses.Addresses.Single();
        var address = new UriBuilder(boundAddress) { Host = "localhost" }.Uri;
        using var handler = new SocketsHttpHandler { UseProxy = false };
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        policy.CustomTrustStore.Add(scenario == CertificateScenario.Untrusted ? unrelatedCertificate : serverCertificate);
        handler.SslOptions.CertificateChainPolicy = policy;
        if (scenario == CertificateScenario.Expired)
        {
            using var chain = new X509Chain { ChainPolicy = policy };
            Assert.False(chain.Build(serverCertificate));
            Assert.Contains(chain.ChainStatus, status => status.Status.HasFlag(X509ChainStatusFlags.NotTimeValid));
        }
        if (!useGrpc)
        {
            using var client = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
            if (scenario == CertificateScenario.Valid)
            {
                using var response = await client.GetAsync(new Uri(address, "/tls-probe"), CancellationToken.None);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }
            else
            {
                var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
                    client.GetAsync(new Uri(address, "/tls-probe"), CancellationToken.None));
                Assert.Equal(HttpRequestError.SecureConnectionError, exception.HttpRequestError);
            }
            return;
        }
        using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpHandler = handler });
        var method = new Method<EventEnvelope, EventReceipt>(MethodType.Unary,
            Ingestion.Descriptor.FullName, "SubmitEvent",
            Marshallers.Create(value => value.ToByteArray(), EventEnvelope.Parser.ParseFrom),
            Marshallers.Create(value => value.ToByteArray(), EventReceipt.Parser.ParseFrom));
        async Task<EventReceipt> Submit(EventEnvelope envelope)
        {
            using var call = channel.CreateCallInvoker().AsyncUnaryCall(method, null,
                new CallOptions(deadline: DateTime.UtcNow.AddSeconds(10)), envelope);
            return await call.ResponseAsync;
        }
        if (scenario == CertificateScenario.Valid)
        {
            var receipt = await Submit(new EventEnvelope { MessageId = "compatibility-probe" });
            Assert.Equal("compatibility-probe", receipt.AcceptedMessageId);
        }
        else
        {
            var exception = await Assert.ThrowsAsync<RpcException>(() => Submit(new EventEnvelope()));
            var transportError = Assert.IsType<HttpRequestException>(exception.Status.DebugException);
            Assert.Equal(HttpRequestError.SecureConnectionError, transportError.HttpRequestError);
        }
        await app.StopAsync(CancellationToken.None);
    }

    private static X509Certificate2 CreateCertificate(bool expired = false, string hostname = "localhost")
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={hostname}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(hostname);
        request.CertificateExtensions.Add(names.Build());
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(expired ? now.AddDays(-2) : now.AddMinutes(-1),
            expired ? now.AddDays(-1) : now.AddHours(1));
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    public enum CertificateScenario { Valid, Untrusted, Expired, WrongHostname }

    public sealed class TransportProbe : Ingestion.IngestionBase
    {
        public override Task<EventReceipt> SubmitEvent(EventEnvelope request, ServerCallContext context) =>
            Task.FromResult(new EventReceipt { AcceptedMessageId = request.MessageId });
    }
}

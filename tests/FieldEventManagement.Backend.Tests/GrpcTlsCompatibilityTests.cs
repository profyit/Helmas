using System.Net;
using System.Net.Security;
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
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests;

public sealed class GrpcTlsCompatibilityTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnaryGrpcRequiresATrustedTlsCertificate(bool trustServer)
    {
        using var serverCertificate = CreateCertificate();
        using var unrelatedCertificate = CreateCertificate();
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["AllowedHosts"] = "localhost";
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, endpoint =>
        {
            endpoint.Protocols = HttpProtocols.Http2;
            endpoint.UseHttps(serverCertificate);
        }));
        builder.Services.AddGrpc();
        await using var app = builder.Build();
        app.MapGrpcService<TransportProbe>();
        await app.StartAsync(CancellationToken.None);
        var boundAddress = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var address = new UriBuilder(boundAddress) { Host = "localhost" }.Uri;
        using var handler = new SocketsHttpHandler { UseProxy = false };
        bool? certificateAccepted = null;
        handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
        {
            if (certificate is null || (errors & (SslPolicyErrors.RemoteCertificateNameMismatch
                | SslPolicyErrors.RemoteCertificateNotAvailable)) != 0)
            {
                certificateAccepted = false;
                return false;
            }
            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(trustServer ? serverCertificate : unrelatedCertificate);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            using var leaf = new X509Certificate2(certificate);
            certificateAccepted = chain.Build(leaf);
            return certificateAccepted.Value;
        };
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
        if (trustServer)
        {
            var receipt = await Submit(new EventEnvelope { MessageId = "compatibility-probe" });
            Assert.Equal("compatibility-probe", receipt.AcceptedMessageId);
            Assert.True(certificateAccepted);
        }
        else
        {
            await Assert.ThrowsAsync<RpcException>(() => Submit(new EventEnvelope()));
            Assert.False(certificateAccepted);
        }
        await app.StopAsync(CancellationToken.None);
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    public sealed class TransportProbe : Ingestion.IngestionBase
    {
        public override Task<EventReceipt> SubmitEvent(EventEnvelope request, ServerCallContext context) =>
            Task.FromResult(new EventReceipt { AcceptedMessageId = request.MessageId });
    }
}

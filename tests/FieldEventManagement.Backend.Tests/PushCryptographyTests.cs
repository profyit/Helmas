using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Backend.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class PushCryptographyTests
{
    [Fact]
    public async Task SenderProducesAuthenticatedDecryptablePayloadAndVerifiableVapidClaims()
    {
        using var receiver = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var parameters = receiver.ExportParameters(false);
        byte[] receiverPublic = [4, .. parameters.Q.X!, .. parameters.Q.Y!];
        var auth = RandomNumberGenerator.GetBytes(16);
        var settings = PushTestData.Options();
        var secrets = new PushSecrets(new EphemeralDataProtectionProvider());
        const string endpoint = "https://fcm.googleapis.com/independent-crypto";
        var subscription = new PushSubscription
        {
            UserId = "recipient",
            DeviceId = "browser",
            EndpointHash = "hash",
            Endpoint = secrets.Protect(endpoint),
            P256dh = secrets.Protect(WebEncoders.Base64UrlEncode(receiverPublic)),
            Auth = secrets.Protect(WebEncoders.Base64UrlEncode(auth))
        };
        var notification = new PushNotification(Guid.NewGuid(), Guid.NewGuid());
        using var wire = new CaptureRequest();
        using var http = new HttpClient(wire);
        var sender = new PushSender(http, secrets,
            new PushEndpointPolicy(Options.Create(settings), new PublicTestResolver()), Options.Create(settings), TimeProvider.System);
        var before = DateTimeOffset.UtcNow;
        Assert.Equal(PushOutcome.Accepted, (await sender.SendAsync(subscription, notification, CancellationToken.None)).Outcome);
        Assert.Equal("aes128gcm", wire.Encoding);

        // Independent receiver: RFC 8291 key agreement/HKDF and RFC 8188 authenticated record decoding.
        var plaintext = Decrypt(wire.Payload, receiver, receiverPublic, auth);
        using var payload = JsonDocument.Parse(plaintext);
        var text = payload.RootElement.GetProperty("notification");
        Assert.Equal("Field event update", text.GetProperty("title").GetString());
        Assert.Contains(notification.EventId!.Value.ToString(), plaintext, StringComparison.Ordinal);
        Assert.Contains(notification.Id.ToString(), plaintext, StringComparison.Ordinal);
        var corrupted = wire.Payload.ToArray();
        corrupted[^1] ^= 1;
        Assert.Throws<AuthenticationTagMismatchException>(() => Decrypt(corrupted, receiver, receiverPublic, auth));
        var wrongAuth = auth.ToArray(); wrongAuth[0] ^= 1;
        Assert.Throws<AuthenticationTagMismatchException>(() => Decrypt(wire.Payload, receiver, receiverPublic, wrongAuth));

        Assert.StartsWith("vapid ", wire.Authorization, StringComparison.OrdinalIgnoreCase);
        var fields = wire.Authorization[6..].Split(',').Select(value => value.Trim().Split('=', 2))
            .ToDictionary(value => value[0], value => value[1], StringComparer.Ordinal);
        Assert.Equal(settings.PublicKey, fields["k"]);
        var jwt = fields["t"].Split('.');
        Assert.Equal(3, jwt.Length);
        using var header = JsonDocument.Parse(WebEncoders.Base64UrlDecode(jwt[0]));
        Assert.Equal("ES256", header.RootElement.GetProperty("alg").GetString());
        using var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(jwt[1]));
        Assert.Equal("https://fcm.googleapis.com", claims.RootElement.GetProperty("aud").GetString());
        Assert.Equal(settings.Subject, claims.RootElement.GetProperty("sub").GetString());
        var expiry = DateTimeOffset.FromUnixTimeSeconds(claims.RootElement.GetProperty("exp").GetInt64());
        Assert.InRange(expiry, before, DateTimeOffset.UtcNow.AddHours(24));
        var publicKey = WebEncoders.Base64UrlDecode(fields["k"]);
        using var verifier = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new() { X = publicKey[1..33], Y = publicKey[33..65] }
        });
        var signed = Encoding.ASCII.GetBytes(jwt[0] + "." + jwt[1]);
        var signature = WebEncoders.Base64UrlDecode(jwt[2]);
        Assert.True(verifier.VerifyData(signed, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        signed[0] ^= 1;
        Assert.False(verifier.VerifyData(signed, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    private static string Decrypt(byte[] payload, ECDiffieHellman receiver, byte[] receiverPublic, byte[] auth)
    {
        Assert.True(payload.Length > 21 + 65 + 16);
        var salt = payload[..16];
        var recordSize = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(16, 4));
        Assert.Equal(65, payload[20]);
        var serverPublic = payload[21..86];
        Assert.Equal(4, serverPublic[0]);
        using var server = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new() { X = serverPublic[1..33], Y = serverPublic[33..65] }
        });
        var shared = receiver.DeriveRawSecretAgreement(server.PublicKey);
        byte[] info = [.. Encoding.ASCII.GetBytes("WebPush: info\0"), .. receiverPublic, .. serverPublic];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, auth, info);
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var body = payload[86..];
        Assert.True(recordSize > body.Length);
        var plaintext = new byte[body.Length - 16];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, body.AsSpan(0, body.Length - 16), body.AsSpan(body.Length - 16), plaintext);
        var end = plaintext.Length - 1;
        while (end >= 0 && plaintext[end] == 0) end--;
        Assert.True(end >= 0);
        Assert.Equal(2, plaintext[end]);
        return Encoding.UTF8.GetString(plaintext, 0, end);
    }

    private sealed class CaptureRequest : HttpMessageHandler
    {
        public byte[] Payload { get; private set; } = [];
        public string Authorization { get; private set; } = "";
        public string Encoding { get; private set; } = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Payload = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Authorization = request.Headers.Authorization!.ToString();
            Encoding = Assert.Single(request.Content.Headers.ContentEncoding);
            return new(HttpStatusCode.Created);
        }
    }
}

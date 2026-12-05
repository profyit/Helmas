using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FieldEventManagement.Backend.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class CertificateRegistrationTests
{
    [Fact]
    public async Task ProductionRegistrationLoadsExplicitCertificatesAndIssuesAVerifiableToken()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Isolated test issuer", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        var path = Path.Combine(Path.GetTempPath(), $"field-events-issuer-{Guid.NewGuid():N}.pfx");
        var password = Guid.NewGuid().ToString("N");
        try
        {
            await File.WriteAllBytesAsync(path, certificate.Export(X509ContentType.Pfx, password));
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Issuer"] = "https://identity.tests.localhost/",
                ["Authentication:SpaOrigin"] = "https://client.tests.localhost",
                ["Authentication:SpaClientId"] = "test-spa",
                ["Authentication:SigningCertificatePath"] = path,
                ["Authentication:SigningCertificatePassword"] = password,
                ["Authentication:EncryptionCertificatePath"] = path,
                ["Authentication:EncryptionCertificatePassword"] = password
            });
            builder.AddApplicationAuthentication();
            await using var services = builder.Services.BuildServiceProvider(validateScopes: true);
            var options = services.GetRequiredService<IOptions<OpenIddictServerOptions>>().Value;
            var signing = Assert.Single(options.SigningCredentials);
            var encryption = Assert.Single(options.EncryptionCredentials);
            Assert.Equal(certificate.Thumbprint, Assert.IsType<X509SecurityKey>(signing.Key).Certificate.Thumbprint);
            Assert.Equal(certificate.Thumbprint, Assert.IsType<X509SecurityKey>(encryption.Key).Certificate.Thumbprint);
            var handler = new JsonWebTokenHandler();
            var token = handler.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = options.Issuer!.AbsoluteUri,
                Audience = "test-audience",
                Claims = new Dictionary<string, object> { ["sub"] = "test-user" },
                SigningCredentials = signing,
                EncryptingCredentials = encryption,
                Expires = DateTime.UtcNow.AddMinutes(1)
            });
            var validated = await handler.ValidateTokenAsync(token, new TokenValidationParameters
            {
                ValidIssuer = options.Issuer.AbsoluteUri,
                ValidAudience = "test-audience",
                IssuerSigningKey = new X509SecurityKey(certificate),
                TokenDecryptionKey = new X509SecurityKey(certificate)
            });
            Assert.True(validated.IsValid, validated.Exception?.GetType().Name);
            Assert.Equal("test-user", validated.Claims["sub"]);
        }
        finally { File.Delete(path); }
    }
}

namespace FieldEventManagement.Backend.Authentication;

public sealed class AuthenticationOptions
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "field-events-api";
    public string SpaClientId { get; set; } = "";
    public string SpaOrigin { get; set; } = "";
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan AuthorizationCodeLifetime { get; set; } = TimeSpan.FromMinutes(2);
    public string SigningCertificatePath { get; set; } = "";
    public string SigningCertificatePassword { get; set; } = "";
    public string EncryptionCertificatePath { get; set; } = "";
    public string EncryptionCertificatePassword { get; set; } = "";
    public int LoginPermitLimit { get; set; } = 10;
    public TimeSpan LoginWindow { get; set; } = TimeSpan.FromMinutes(1);
    public int TokenExchangeQueueLimit { get; set; } = 32;
    public TimeSpan TokenExchangeTimeout { get; set; } = TimeSpan.FromSeconds(30);
    public long MaxRequestBodyBytes { get; set; } = 16384;
}

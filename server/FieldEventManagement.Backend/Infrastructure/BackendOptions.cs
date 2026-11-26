using Microsoft.Data.SqlClient;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed class BackendOptions
{
    public const string SectionName = "Backend";
    public string SqlConnectionString { get; set; } = "";
    public string[] AllowedOrigins { get; set; } = [];

    public static bool IsValid(BackendOptions options)
    {
        try
        {
            var connection = new SqlConnectionStringBuilder(options.SqlConnectionString);
            return !string.IsNullOrWhiteSpace(connection.DataSource)
                && !string.IsNullOrWhiteSpace(connection.InitialCatalog)
                && connection.Encrypt != SqlConnectionEncryptOption.Optional
                && !connection.TrustServerCertificate
                && options.AllowedOrigins.Length > 0
                && options.AllowedOrigins.All(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                    && uri.Scheme == Uri.UriSchemeHttps && uri.AbsolutePath == "/"
                    && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
                    && string.IsNullOrEmpty(uri.UserInfo) && !origin.EndsWith('/'));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

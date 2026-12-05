using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed class BackendOptionsValidator : IValidateOptions<BackendOptions>
{
    public ValidateOptionsResult Validate(string? name, BackendOptions options)
    {
        var failures = new List<string>();
        if (options.SqlRetryCount < 0)
            failures.Add("Backend:SqlRetryCount cannot be negative.");
        if (options.InitializationTimeout <= TimeSpan.Zero || options.InitializationTimeout.TotalMilliseconds > uint.MaxValue - 1)
            failures.Add("Backend:InitializationTimeout must be positive and fit the cancellation timer range.");
        if (!Enum.IsDefined(options.DatabaseProvider)) failures.Add("Backend:DatabaseProvider is invalid.");
        else if (options.DatabaseProvider == BackendDatabaseProvider.SqlServer) ValidateSqlConnection(options.SqlConnectionString, failures);
        else ValidateSqliteConnection(options.SqliteConnectionString, failures);
        ValidateOrigins(options.AllowedOrigins, failures);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateSqliteConnection(string value, List<string> failures)
    {
        try
        {
            var connection = new SqliteConnectionStringBuilder(value);
            if (string.IsNullOrWhiteSpace(connection.DataSource) || connection.DataSource == ":memory:" || connection.Mode == SqliteOpenMode.Memory)
                failures.Add("Backend:SqliteConnectionString must target a durable SQLite file.");
        }
        catch (ArgumentException) { failures.Add("Backend:SqliteConnectionString is invalid."); }
    }

    private static void ValidateSqlConnection(string connectionString, List<string> failures)
    {
        try
        {
            var connection = new SqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(connection.DataSource) || string.IsNullOrWhiteSpace(connection.InitialCatalog)
                || connection.Encrypt == SqlConnectionEncryptOption.Optional || connection.TrustServerCertificate)
                failures.Add("Backend:SqlConnectionString requires a server, database, encryption and certificate validation.");
            ValidateSqlIdentity(connection, failures);
        }
        catch (ArgumentException)
        {
            failures.Add("Backend:SqlConnectionString must be a valid encrypted SQL connection string.");
        }
    }

    private static void ValidateSqlIdentity(SqlConnectionStringBuilder connection, List<string> failures)
    {
        if (!connection.IntegratedSecurity
            && connection.Authentication is SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword
            && MissingCredentials(connection))
            failures.Add("Backend:SqlConnectionString requires SQL credentials or an explicit supported authentication mode.");
    }

    private static bool MissingCredentials(SqlConnectionStringBuilder connection) =>
        string.IsNullOrWhiteSpace(connection.UserID) || string.IsNullOrWhiteSpace(connection.Password);

    private static void ValidateOrigins(string[] origins, List<string> failures)
    {
        if (origins.Length == 0) failures.Add("Backend:AllowedOrigins requires at least one HTTPS origin.");
        for (var index = 0; index < origins.Length; index++)
        {
            var origin = origins[index];
            if (!ValidOriginText(origin))
                failures.Add($"Backend:AllowedOrigins:{index} must be an exact HTTPS origin without paths, credentials or wildcards.");
        }
    }

    private static bool ValidOriginText(string origin) => Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && ValidOrigin(uri) && !origin.EndsWith('/');

    private static bool ValidOrigin(Uri uri) => uri.Scheme == Uri.UriSchemeHttps && uri.AbsolutePath == "/"
        && !uri.Host.Contains('*') && HasNoExtras(uri);

    private static bool HasNoExtras(Uri uri) => string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && string.IsNullOrEmpty(uri.UserInfo);
}

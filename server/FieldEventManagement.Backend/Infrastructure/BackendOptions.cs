namespace FieldEventManagement.Backend.Infrastructure;

public enum BackendDatabaseProvider { SqlServer = 1, Sqlite = 2 }

public sealed class BackendOptions
{
    public const string SectionName = "Backend";
    public string SqlConnectionString { get; set; } = "";
    public BackendDatabaseProvider DatabaseProvider { get; set; } = BackendDatabaseProvider.SqlServer;
    public string SqliteConnectionString { get; set; } = "";
    public string[] AllowedOrigins { get; set; } = [];
    public int SqlRetryCount { get; set; } = 3;
    public TimeSpan InitializationTimeout { get; set; } = TimeSpan.FromMinutes(1);
}

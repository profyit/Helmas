namespace FieldEventManagement.Backend.Infrastructure;

public sealed class BackendOptions
{
    public const string SectionName = "Backend";
    public string SqlConnectionString { get; set; } = "";
    public string[] AllowedOrigins { get; set; } = [];
    public int SqlRetryCount { get; set; } = 3;
    public TimeSpan InitializationTimeout { get; set; } = TimeSpan.FromMinutes(1);
}

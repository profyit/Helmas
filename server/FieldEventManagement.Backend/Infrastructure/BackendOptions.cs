namespace FieldEventManagement.Backend.Infrastructure;

public sealed class BackendOptions
{
    public const string SectionName = "Backend";
    public string SqlConnectionString { get; set; } = "";
    public string[] AllowedOrigins { get; set; } = [];

    public static bool IsValid(BackendOptions options) => new BackendOptionsValidator().Validate(null, options).Succeeded;
}

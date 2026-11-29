namespace FieldEventManagement.Backend.Persistence;

public static class StorageLimits
{
    public const string IdentifierCollation = "Latin1_General_100_BIN2";
    public const int ClientId = 100;
    public const int NotificationMessage = 500;
    public const int Audience = 256;
    public const int InvalidationPayload = 2000;
    public const int LeaseOwner = 128;
    public const int ErrorCode = 128;
    public const int DeviceId = 128;
    public const int SessionId = 128;
    public const int PushEndpoint = 2048;
    public const int ProtectedPushEndpoint = 8192;
    public const int ProtectedPushKey = 1024;
    public const int PushKey = 256;
    public const int LookupCode = 64;
    public const int LookupDisplayName = 64;
}

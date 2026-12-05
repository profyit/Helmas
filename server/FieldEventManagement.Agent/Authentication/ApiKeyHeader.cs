using Microsoft.AspNetCore.Http;

namespace FieldEventManagement.Agent.Authentication;

internal static class ApiKeyHeader
{
    private const int MaximumKeyCharacters = 512;

    public static string? Read(HttpRequest request, string name)
    {
        if (!request.IsHttps || !request.Headers.TryGetValue(name, out var values) || values.Count != 1)
            return null;
        return values[0] is { Length: > 0 and <= MaximumKeyCharacters } key ? key : null;
    }
}

using Microsoft.AspNetCore.Http;

namespace FieldEventManagement.Agent.Authentication;

internal static class ApiKeyHeader
{
    private const int MaximumKeyCharacters = 512;

    public static string? Read(HttpRequest request, string name)
    {
        if (!request.IsHttps || !request.Headers.TryGetValue(name, out var values) || values.Count != 1)
            return null;
        var key = values[0];
        return ValidLength(key) ? key : null;
    }

    private static bool ValidLength(string? key) => key is { Length: > 0 and <= MaximumKeyCharacters };
}

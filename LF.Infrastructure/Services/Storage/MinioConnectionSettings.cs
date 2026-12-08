using System.Data.Common;

namespace LF.Infrastructure.Services.Storage;

/// <summary>
/// Endpoint and credentials parsed from the "minio" connection string. Accepts the two shapes in
/// use: a bare URL, or <c>Endpoint=...;AccessKey=...;SecretKey=...[;UseSsl=true]</c>.
/// </summary>
internal sealed record MinioConnectionSettings(Uri Endpoint, string? AccessKey, string? SecretKey, bool UseSsl = false)
{
    private const string EndpointKey = "Endpoint";
    private const string AccessKeyKey = "AccessKey";
    private const string SecretKeyKey = "SecretKey";
    private const string UseSslKey = "UseSsl";

    public static MinioConnectionSettings Parse(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("The MinIO connection string ('minio') is not configured.");

        if (Uri.TryCreate(connectionString, UriKind.Absolute, out var uri))
            return new MinioConnectionSettings(uri, null, null);

        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };

        if (!builder.TryGetValue(EndpointKey, out var endpointValue)
            || !Uri.TryCreate(endpointValue.ToString(), UriKind.Absolute, out var endpoint))
        {
            throw new InvalidOperationException(
                $"The MinIO connection string must be a URL or contain '{EndpointKey}=<url>'.");
        }

        var useSsl = builder.TryGetValue(UseSslKey, out var useSslValue)
            && bool.TryParse(useSslValue as string, out var parsed)
            && parsed;

        // Credentials are all-or-nothing: a blank AccessKey or SecretKey leaves the client anonymous
        // rather than half-configured.
        if (builder.TryGetValue(AccessKeyKey, out var accessKeyValue)
            && accessKeyValue is string { Length: > 0 } accessKey
            && builder.TryGetValue(SecretKeyKey, out var secretKeyValue)
            && secretKeyValue is string { Length: > 0 } secretKey)
        {
            return new MinioConnectionSettings(endpoint, accessKey, secretKey, useSsl);
        }

        return new MinioConnectionSettings(endpoint, null, null, useSsl);
    }
}

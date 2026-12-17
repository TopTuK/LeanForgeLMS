using System.ComponentModel.DataAnnotations;

namespace LF.WebApi.Models.Options;

// The OpenIddict authorization server that issues tokens for LF.McpServer.
public class OAuthServerOptions
{
    public const string SectionName = "OAuthServer";

    // Public base URL of LF.WebApi ("https://lms.example.com/"). Leave empty to derive it from the
    // request, which is only reliable when nothing rewrites the scheme or host in front of the app.
    public string? Issuer { get; set; }

    // The MCP endpoint's canonical URL. It is the only resource (RFC 8707) tokens are issued for and
    // becomes their "aud" claim, so it must match LF.McpServer's Mcp:ResourceUrl exactly.
    [Required, Url]
    public string McpResourceUrl { get; set; } = null!;

    [Range(1, 1440)]
    public int AccessTokenLifetimeMinutes { get; set; } = 30;

    [Range(1, 365)]
    public int RefreshTokenLifetimeDays { get; set; } = 14;

    // PFX files with private keys. Without them the server falls back to dev certificates in
    // Development and to ephemeral keys elsewhere (every restart then invalidates issued tokens).
    public string? SigningCertificatePath { get; set; }
    public string? SigningCertificatePassword { get; set; }
    public string? EncryptionCertificatePath { get; set; }
    public string? EncryptionCertificatePassword { get; set; }

    // Lets the OAuth endpoints answer plain-HTTP requests outside Development (local docker-compose,
    // which has no TLS). Behind a TLS-terminating proxy, forward X-Forwarded-Proto instead.
    public bool AllowInsecureHttp { get; set; }

    // Dynamic client registrations allowed per client IP per hour.
    [Range(1, 1000)]
    public int RegistrationsPerHour { get; set; } = 10;
}

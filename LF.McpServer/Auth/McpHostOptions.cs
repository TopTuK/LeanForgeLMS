using System.ComponentModel.DataAnnotations;

namespace LF.McpServer.Auth;

public sealed class McpHostOptions
{
    public const string SectionName = "Mcp";

    // The OAuth authorization server (LF.WebApi) — must equal its OAuthServer:Issuer / the "iss" claim.
    [Required, Url]
    public string Issuer { get; set; } = null!;

    // This server's canonical MCP URL; tokens must carry it as their audience (LF.WebApi OAuthServer:McpResourceUrl).
    [Required, Url]
    public string ResourceUrl { get; set; } = null!;

    // Optional internal address of LF.WebApi (e.g. http://lf-webapi:8080) used to fetch the issuer's
    // discovery document and signing keys when the public issuer URL isn't reachable from this host.
    [Url]
    public string? IssuerBackchannelUrl { get; set; }
}

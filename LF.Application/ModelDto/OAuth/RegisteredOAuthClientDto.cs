namespace LF.Application.ModelDto.OAuth;

public sealed class RegisteredOAuthClientDto
{
    public string ClientId { get; init; } = null!;
    public string ClientName { get; init; } = null!;
    public IReadOnlyList<string> RedirectUris { get; init; } = [];
    public IReadOnlyList<string> Scopes { get; init; } = [];
    public DateTimeOffset IssuedAt { get; init; }
}

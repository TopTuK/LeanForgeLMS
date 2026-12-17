namespace LF.Application.ModelDto.OAuth;

public sealed class RegisterOAuthClientDto
{
    public string ClientName { get; init; } = null!;
    public IReadOnlyList<Uri> RedirectUris { get; init; } = [];
    public IReadOnlyList<string> Scopes { get; init; } = [];
    public IReadOnlyList<string> Resources { get; init; } = [];
}

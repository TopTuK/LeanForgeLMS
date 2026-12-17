using LF.Application.ModelDto.OAuth;

namespace LF.Application.Services.OAuth;

public interface IOAuthClientRegistry
{
    Task<RegisteredOAuthClientDto> RegisterPublicClientAsync(RegisterOAuthClientDto dto, CancellationToken cancellationToken = default);
    Task<string?> FindClientDisplayNameAsync(string clientId, CancellationToken cancellationToken = default);
}

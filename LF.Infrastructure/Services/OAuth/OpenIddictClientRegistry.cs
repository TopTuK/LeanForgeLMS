using LF.Application.ModelDto.OAuth;
using LF.Application.Services.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.Infrastructure.Services.OAuth;

internal sealed class OpenIddictClientRegistry(
    IOpenIddictApplicationManager applicationManager,
    TimeProvider timeProvider) : IOAuthClientRegistry
{
    public async Task<RegisteredOAuthClientDto> RegisterPublicClientAsync(RegisterOAuthClientDto dto, CancellationToken cancellationToken = default)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = Guid.NewGuid().ToString("N"),
            ClientType = ClientTypes.Public,
            ApplicationType = ApplicationTypes.Native,
            ConsentType = ConsentTypes.Explicit,
            DisplayName = dto.ClientName,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };

        foreach (var redirectUri in dto.RedirectUris)
            descriptor.RedirectUris.Add(redirectUri);

        foreach (var scope in dto.Scopes)
            descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);

        foreach (var resource in dto.Resources)
            descriptor.Permissions.Add(Permissions.Prefixes.Resource + resource);

        await applicationManager.CreateAsync(descriptor, cancellationToken);

        return new RegisteredOAuthClientDto
        {
            ClientId = descriptor.ClientId,
            ClientName = dto.ClientName,
            // OpenIddict stores and matches OriginalString ordinally, so echo exactly that back to the client.
            RedirectUris = [.. dto.RedirectUris.Select(u => u.OriginalString)],
            Scopes = dto.Scopes,
            IssuedAt = timeProvider.GetUtcNow(),
        };
    }

    public async Task<string?> FindClientDisplayNameAsync(string clientId, CancellationToken cancellationToken = default)
    {
        var application = await applicationManager.FindByClientIdAsync(clientId, cancellationToken);
        return application is null ? null : await applicationManager.GetDisplayNameAsync(application, cancellationToken);
    }
}

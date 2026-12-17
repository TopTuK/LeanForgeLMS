using System.Security.Claims;
using LF.Application.Services.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.Infrastructure.Services.OAuth;

internal sealed class OpenIddictConsentStore(
    IOpenIddictApplicationManager applicationManager,
    IOpenIddictAuthorizationManager authorizationManager) : IOAuthConsentStore
{
    public async Task<string?> FindConsentAsync(int userId, string clientId, IReadOnlyList<string> scopes, CancellationToken cancellationToken = default)
    {
        var application = await applicationManager.FindByClientIdAsync(clientId, cancellationToken);
        if (application is null)
            return null;

        var applicationId = await applicationManager.GetIdAsync(application, cancellationToken);

        await foreach (var authorization in authorizationManager.FindAsync(
            subject: userId.ToString(),
            client: applicationId,
            status: Statuses.Valid,
            type: AuthorizationTypes.Permanent,
            scopes: [.. scopes],
            cancellationToken))
        {
            return await authorizationManager.GetIdAsync(authorization, cancellationToken);
        }

        return null;
    }

    public async Task<string?> GrantConsentAsync(int userId, string clientId, IReadOnlyList<string> scopes, CancellationToken cancellationToken = default)
    {
        var application = await applicationManager.FindByClientIdAsync(clientId, cancellationToken);
        if (application is null)
            return null;

        var applicationId = await applicationManager.GetIdAsync(application, cancellationToken);

        var identity = new ClaimsIdentity(authenticationType: "OAuthConsent");
        identity.SetClaim(Claims.Subject, userId.ToString());

        var authorization = await authorizationManager.CreateAsync(
            identity: identity,
            subject: userId.ToString(),
            client: applicationId!,
            type: AuthorizationTypes.Permanent,
            scopes: [.. scopes],
            cancellationToken);

        return await authorizationManager.GetIdAsync(authorization, cancellationToken);
    }
}

namespace LF.Application.Services.OAuth;

// A user's standing consent for an OAuth client. Returned ids link issued tokens to the consent,
// so revoking it revokes them.
public interface IOAuthConsentStore
{
    // The id of a valid consent covering every requested scope, or null.
    Task<string?> FindConsentAsync(int userId, string clientId, IReadOnlyList<string> scopes, CancellationToken cancellationToken = default);

    // Null when the client does not exist.
    Task<string?> GrantConsentAsync(int userId, string clientId, IReadOnlyList<string> scopes, CancellationToken cancellationToken = default);
}

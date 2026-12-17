using System.Text.Json.Serialization;
using FluentValidation;
using LF.Application.Common.OAuth;

namespace LF.WebApi.Endpoints;

// RFC 7591 dynamic client registration request (snake_case on the wire).
public sealed record OAuthClientRegistrationRequest(
    [property: JsonPropertyName("redirect_uris")] IReadOnlyList<string>? RedirectUris,
    [property: JsonPropertyName("client_name")] string? ClientName,
    [property: JsonPropertyName("grant_types")] IReadOnlyList<string>? GrantTypes,
    [property: JsonPropertyName("response_types")] IReadOnlyList<string>? ResponseTypes,
    [property: JsonPropertyName("token_endpoint_auth_method")] string? TokenEndpointAuthMethod,
    [property: JsonPropertyName("scope")] string? Scope);

public sealed record OAuthClientRegistrationResponse(
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("client_id_issued_at")] long ClientIdIssuedAt,
    [property: JsonPropertyName("client_name")] string ClientName,
    [property: JsonPropertyName("redirect_uris")] IReadOnlyList<string> RedirectUris,
    [property: JsonPropertyName("grant_types")] IReadOnlyList<string> GrantTypes,
    [property: JsonPropertyName("response_types")] IReadOnlyList<string> ResponseTypes,
    [property: JsonPropertyName("token_endpoint_auth_method")] string TokenEndpointAuthMethod,
    [property: JsonPropertyName("scope")] string Scope);

// RFC 7591 section 3.2.2 error body.
public sealed record OAuthRegistrationErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string ErrorDescription);

public sealed record OAuthConsentResponse(string ClientId, string ClientName, IReadOnlyList<string> Scopes);

public sealed record OAuthConsentRequest(string ClientId, string? Scope);

public sealed class OAuthClientRegistrationRequestValidator : AbstractValidator<OAuthClientRegistrationRequest>
{
    public const int MaxRedirectUris = 5;
    public const int MaxClientNameLength = 100;

    public static readonly IReadOnlyList<string> SupportedGrantTypes = ["authorization_code", "refresh_token"];
    public static readonly IReadOnlyList<string> SupportedResponseTypes = ["code"];

    // Schemes a browser could execute or that point at local resources; never valid redirect targets.
    private static readonly HashSet<string> BlockedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "javascript", "data", "file", "vbscript", "about", "blob", "ftp", "ws", "wss",
    };

    public OAuthClientRegistrationRequestValidator()
    {
        RuleFor(x => x.RedirectUris)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("At least one redirect URI is required.")
            .Must(uris => uris!.Count <= MaxRedirectUris).WithMessage($"At most {MaxRedirectUris} redirect URIs are allowed.");

        RuleForEach(x => x.RedirectUris)
            .Must(IsAllowedRedirectUri)
            .WithMessage("Redirect URI '{PropertyValue}' must be https, http on a loopback host, or a private-use app scheme, without a fragment or an 'iss' query parameter.");

        RuleFor(x => x.ClientName).MaximumLength(MaxClientNameLength);

        RuleFor(x => x.GrantTypes)
            .Must(types => types!.All(SupportedGrantTypes.Contains))
            .When(x => x.GrantTypes is not null)
            .WithMessage($"grant_types may only contain: {string.Join(", ", SupportedGrantTypes)}.");

        RuleFor(x => x.ResponseTypes)
            .Must(types => types!.All(SupportedResponseTypes.Contains))
            .When(x => x.ResponseTypes is not null)
            .WithMessage($"response_types may only contain: {string.Join(", ", SupportedResponseTypes)}.");

        RuleFor(x => x.TokenEndpointAuthMethod)
            .Equal("none")
            .When(x => x.TokenEndpointAuthMethod is not null)
            .WithMessage("Only public clients are supported (token_endpoint_auth_method must be \"none\").");

        RuleFor(x => x.Scope)
            .Must(scope => ParseScopes(scope).All(s => OAuthScopes.All.Contains(s) || s == "offline_access"))
            .WithMessage($"scope may only contain: {string.Join(" ", OAuthScopes.All)} offline_access.");
    }

    public static bool IsAllowedRedirectUri(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.Fragment) || HasIssuerParameter(uri))
            return false;

        if (uri.Scheme == Uri.UriSchemeHttps)
            return true;

        if (uri.Scheme == Uri.UriSchemeHttp)
            return uri.IsLoopback;

        // Native clients (e.g. cursor://, vscode://) use private-use schemes (RFC 8252, section 7.1).
        return !BlockedSchemes.Contains(uri.Scheme);
    }

    // OpenIddict refuses to store such a URI (RFC 9207 reserves iss for the response), which would surface as a 500.
    private static bool HasIssuerParameter(Uri uri) =>
        Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query).ContainsKey("iss");

    public static IReadOnlyList<string> ParseScopes(string? scope) =>
        string.IsNullOrWhiteSpace(scope) ? [] : scope.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

using System.Security.Claims;
using LF.Application.Common.OAuth;
using LF.Application.ModelDto.OAuth;
using LF.Application.ModelDto.User;
using LF.Application.Services.OAuth;
using LF.WebApi.Auth;
using LF.WebApi.Common;
using LF.WebApi.Models.Options;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.WebApi.Endpoints;

/// <summary>
/// OAuth 2.1 endpoints for MCP clients. OpenIddict validates the protocol (client, redirect URI, PKCE,
/// resource) before these handlers run; they decide who gets a token. Users sign in through the
/// normal LMS login (session cookie), and only course authors may grant access.
/// </summary>
public sealed class OAuthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet(OAuthServerSetup.AuthorizationPath, AuthorizeAsync)
            .WithTags("OAuth")
            .ExcludeFromDescription();

        app.MapPost(OAuthServerSetup.TokenPath, ExchangeAsync)
            .WithTags("OAuth")
            .ExcludeFromDescription();

        app.MapPost(OAuthServerSetup.RegistrationPath, RegisterAsync)
            .WithTags("OAuth")
            .RequireRateLimiting(OAuthServerSetup.RegistrationRateLimitPolicy);

        var consent = app.MapGroup("/api/oauth/consent")
            .WithTags("OAuth")
            .RequireAuthorization("CourseCreatorOrAdmin");

        consent.MapGet("/", GetConsentAsync);
        consent.MapPost("/", GrantConsentAsync);
    }

    // Consent is recorded by POST /api/oauth/consent and the SPA then navigates back here. A form post
    // to this endpoint would instead be blocked by the production CSP (form-action 'self' also covers
    // the redirect to the client).
    internal static async Task<IResult> AuthorizeAsync(
        HttpContext httpContext,
        IOAuthUserService oauthUserService,
        IOAuthConsentStore consentStore,
        IOptions<OAuthServerOptions> options,
        ILogger<OAuthEndpoints> logger,
        CancellationToken ct)
    {
        var request = httpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        var session = await httpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        var userId = session.Succeeded ? session.Principal.GetUserId() : null;
        if (userId is null)
        {
            if (request.HasPromptValue(PromptValues.None))
                return Reject(Errors.LoginRequired, "The user is not signed in.");

            var returnUrl = OAuthServerSetup.AuthorizationPath + httpContext.Request.QueryString;
            return TypedResults.Redirect($"/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        }

        // The session JWT's role may be days old; the grant is decided on the current role.
        var author = await oauthUserService.FindCourseAuthorAsync(userId.Value);
        if (author is null)
        {
            logger.LogWarning("OAuthEndpoints::Authorize: user {UserId} is not a course author; denying client {ClientId}", userId, request.ClientId);
            return Reject(Errors.AccessDenied, "Only course authors can connect MCP clients.");
        }

        // Checked before the stored consent: a Deny on this request wins even if an older approval exists.
        if (string.Equals((string?)request[OAuthServerSetup.ConsentDecisionParameter], "denied", StringComparison.Ordinal))
        {
            logger.LogInformation("OAuthEndpoints::Authorize: user {UserId} denied client {ClientId}", userId, request.ClientId);
            return Reject(Errors.AccessDenied, "The user denied the authorization request.");
        }

        var scopes = GrantedScopes(request.GetScopes());
        var authorizationId = await consentStore.FindConsentAsync(userId.Value, request.ClientId!, scopes, ct);
        if (authorizationId is null)
        {
            if (request.HasPromptValue(PromptValues.None))
                return Reject(Errors.ConsentRequired, "The user has not approved this client.");

            return TypedResults.Redirect(OAuthServerSetup.ConsentPath + httpContext.Request.QueryString);
        }

        var principal = CreatePrincipal(author, scopes, [options.Value.McpResourceUrl]);
        principal.SetAuthorizationId(authorizationId);

        logger.LogInformation("OAuthEndpoints::Authorize: issuing code for user {UserId}, client {ClientId}, scopes {Scopes}",
            userId, request.ClientId, string.Join(' ', scopes));

        return TypedResults.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    internal static async Task<IResult> ExchangeAsync(
        HttpContext httpContext,
        IOAuthUserService oauthUserService,
        ILogger<OAuthEndpoints> logger)
    {
        var request = httpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        if (!request.IsAuthorizationCodeGrantType() && !request.IsRefreshTokenGrantType())
            throw new InvalidOperationException("The specified grant type is not supported.");

        var result = await httpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var granted = result.Principal
            ?? throw new InvalidOperationException("The authorization code or refresh token principal is missing.");

        // Demoted or deleted authors lose MCP access at their next token refresh.
        var author = int.TryParse(granted.GetClaim(Claims.Subject), out var userId)
            ? await oauthUserService.FindCourseAuthorAsync(userId)
            : null;
        if (author is null)
        {
            logger.LogWarning("OAuthEndpoints::Exchange: subject {Subject} is no longer a course author; refusing token", granted.GetClaim(Claims.Subject));
            return Reject(Errors.InvalidGrant, "The user is no longer allowed to author courses.");
        }

        var principal = CreatePrincipal(author, granted.GetScopes(), granted.GetResources());
        return TypedResults.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task<Results<Created<OAuthClientRegistrationResponse>, BadRequest<OAuthRegistrationErrorResponse>>> RegisterAsync(
        OAuthClientRegistrationRequest request,
        IOAuthClientRegistry clientRegistry,
        IOptions<OAuthServerOptions> options,
        ILogger<OAuthEndpoints> logger,
        CancellationToken ct)
    {
        var validation = new OAuthClientRegistrationRequestValidator().Validate(request);
        if (!validation.IsValid)
        {
            var failure = validation.Errors[0];
            var error = failure.PropertyName.StartsWith(nameof(OAuthClientRegistrationRequest.RedirectUris), StringComparison.Ordinal)
                ? "invalid_redirect_uri"
                : "invalid_client_metadata";
            return TypedResults.BadRequest(new OAuthRegistrationErrorResponse(error, failure.ErrorMessage));
        }

        var clientName = string.IsNullOrWhiteSpace(request.ClientName) ? "MCP client" : request.ClientName.Trim();
        var client = await clientRegistry.RegisterPublicClientAsync(new RegisterOAuthClientDto
        {
            ClientName = clientName,
            RedirectUris = [.. request.RedirectUris!.Select(u => new Uri(u, UriKind.Absolute))],
            Scopes = [.. OAuthScopes.All, Scopes.OfflineAccess],
            Resources = [options.Value.McpResourceUrl],
        }, ct);

        logger.LogInformation("OAuthEndpoints::Register: registered client {ClientId} ({ClientName}) with {RedirectUriCount} redirect URIs",
            client.ClientId, client.ClientName, client.RedirectUris.Count);

        return TypedResults.Created($"{OAuthServerSetup.RegistrationPath}/{client.ClientId}", new OAuthClientRegistrationResponse(
            client.ClientId,
            client.IssuedAt.ToUnixTimeSeconds(),
            client.ClientName,
            client.RedirectUris,
            OAuthClientRegistrationRequestValidator.SupportedGrantTypes,
            OAuthClientRegistrationRequestValidator.SupportedResponseTypes,
            "none",
            string.Join(' ', OAuthScopes.All)));
    }

    private static async Task<Results<Ok<OAuthConsentResponse>, NotFound>> GetConsentAsync(
        string clientId, string? scope, IOAuthClientRegistry clientRegistry, CancellationToken ct)
    {
        var clientName = await clientRegistry.FindClientDisplayNameAsync(clientId, ct);
        if (clientName is null)
            return TypedResults.NotFound();

        var scopes = GrantedScopes(OAuthClientRegistrationRequestValidator.ParseScopes(scope))
            .Where(OAuthScopes.All.Contains)
            .ToList();

        return TypedResults.Ok(new OAuthConsentResponse(clientId, clientName, scopes));
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult>> GrantConsentAsync(
        OAuthConsentRequest request,
        ClaimsPrincipal user,
        IOAuthUserService oauthUserService,
        IOAuthConsentStore consentStore,
        ILogger<OAuthEndpoints> logger,
        CancellationToken ct)
    {
        if (user.GetUserId() is not { } userId || await oauthUserService.FindCourseAuthorAsync(userId) is null)
            return TypedResults.Forbid();

        var scopes = GrantedScopes(OAuthClientRegistrationRequestValidator.ParseScopes(request.Scope));
        var authorizationId = await consentStore.GrantConsentAsync(userId, request.ClientId, scopes, ct);
        if (authorizationId is null)
            return TypedResults.NotFound();

        logger.LogInformation("OAuthEndpoints::GrantConsent: user {UserId} approved client {ClientId} for {Scopes}",
            userId, request.ClientId, string.Join(' ', scopes));

        return TypedResults.NoContent();
    }

    // Requested course scopes, or all of them when the client asked for none; refresh tokens are always allowed.
    public static IReadOnlyList<string> GrantedScopes(IEnumerable<string> requested)
    {
        var courseScopes = requested.Where(OAuthScopes.All.Contains).Distinct().ToList();
        return [.. courseScopes.Count == 0 ? OAuthScopes.All : courseScopes, Scopes.OfflineAccess];
    }

    private static ClaimsPrincipal CreatePrincipal(UserDto author, IEnumerable<string> scopes, IEnumerable<string> resources)
    {
        var identity = new ClaimsIdentity(
            authenticationType: TokenValidationParameters.DefaultAuthenticationType,
            nameType: Claims.Name,
            roleType: Claims.Role);

        identity.SetClaim(Claims.Subject, author.Id.ToString())
            .SetClaim(Claims.Email, author.Email)
            .SetClaim(Claims.Name, $"{author.FirstName} {author.LastName}".Trim())
            .SetClaim(Claims.Role, author.Role.ToString());

        identity.SetScopes(scopes);
        identity.SetResources(resources);
        identity.SetDestinations(_ => [Destinations.AccessToken]);

        return new ClaimsPrincipal(identity);
    }

    private static ForbidHttpResult Reject(string error, string description) =>
        TypedResults.Forbid(
            new AuthenticationProperties(new Dictionary<string, string?>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
            }),
            [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
}

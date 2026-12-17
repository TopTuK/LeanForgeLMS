using LF.WebApi.Auth;
using LF.WebApi.Endpoints;

namespace LF.WebApiTests.Endpoints;

public class OAuthModelsValidatorTests
{
    private static OAuthClientRegistrationRequest Registration(
        IReadOnlyList<string>? redirectUris = null,
        string? scope = null,
        IReadOnlyList<string>? grantTypes = null,
        string? authMethod = null) =>
        new(redirectUris ?? ["http://127.0.0.1:33418/callback"], "Claude", grantTypes, null, authMethod, scope);

    [Theory]
    [InlineData("https://claude.ai/api/mcp/auth_callback")]
    [InlineData("http://localhost:6274/oauth/callback")]
    [InlineData("http://127.0.0.1:33418/callback")]
    [InlineData("http://[::1]:5000/cb")]
    [InlineData("cursor://anysphere.cursor-retrieval/oauth/callback")]
    [InlineData("vscode://vscode.github-authentication/did-authenticate")]
    public void IsAllowedRedirectUri_AcceptsHttpsLoopbackAndAppSchemes(string uri)
    {
        Assert.True(OAuthClientRegistrationRequestValidator.IsAllowedRedirectUri(uri));
    }

    [Theory]
    [InlineData("http://evil.example.com/callback")]
    [InlineData("https://claude.ai/callback#fragment")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/relative/callback")]
    [InlineData("http://127.0.0.1:33418/callback?iss=https%3A%2F%2Fevil.example")]
    [InlineData("cursor://anysphere.cursor-retrieval/oauth/callback?a=1&iss=x")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAllowedRedirectUri_RejectsUnsafeTargets(string? uri)
    {
        Assert.False(OAuthClientRegistrationRequestValidator.IsAllowedRedirectUri(uri));
    }

    [Fact]
    public void Validator_AcceptsATypicalMcpClient()
    {
        var request = Registration(scope: "courses:read courses:write offline_access", grantTypes: ["authorization_code", "refresh_token"], authMethod: "none");

        Assert.True(new OAuthClientRegistrationRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void Validator_RequiresRedirectUris()
    {
        var result = new OAuthClientRegistrationRequestValidator().Validate(Registration(redirectUris: []));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OAuthClientRegistrationRequest.RedirectUris));
    }

    [Fact]
    public void Validator_MissingRedirectUris_FailsInsteadOfThrowing()
    {
        var request = new OAuthClientRegistrationRequest(null, "Claude", null, null, null, null);

        var result = new OAuthClientRegistrationRequestValidator().Validate(request);

        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(OAuthClientRegistrationRequest.RedirectUris), error.PropertyName);
    }

    [Fact]
    public void Validator_LimitsTheNumberOfRedirectUris()
    {
        var uris = Enumerable.Range(0, OAuthClientRegistrationRequestValidator.MaxRedirectUris + 1).Select(i => $"https://a.example/{i}").ToList();

        Assert.False(new OAuthClientRegistrationRequestValidator().Validate(Registration(redirectUris: uris)).IsValid);
    }

    [Theory]
    [InlineData("courses:read admin")]
    [InlineData("openid")]
    public void Validator_RejectsUnknownScopes(string scope)
    {
        Assert.False(new OAuthClientRegistrationRequestValidator().Validate(Registration(scope: scope)).IsValid);
    }

    [Fact]
    public void Validator_RejectsConfidentialClientsAndOtherGrants()
    {
        var validator = new OAuthClientRegistrationRequestValidator();

        Assert.False(validator.Validate(Registration(authMethod: "client_secret_basic")).IsValid);
        Assert.False(validator.Validate(Registration(grantTypes: ["client_credentials"])).IsValid);
    }

    [Theory]
    [InlineData("/connect/authorize")]
    [InlineData("/connect/authorize?client_id=abc&redirect_uri=http%3A%2F%2F127.0.0.1%2Fcb")]
    public void ReturnUrl_AllowsOnlyTheAuthorizeEndpoint(string url)
    {
        Assert.True(OAuthReturnUrl.IsAllowed(url));
        Assert.Equal(url, OAuthReturnUrl.Sanitize(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example.com/connect/authorize")]
    [InlineData("//evil.example.com/connect/authorize")]
    [InlineData("/\\evil.example.com")]
    [InlineData("/connect/authorize/../../courses")]
    [InlineData("/connect/authorizeX")]
    [InlineData("/courses")]
    [InlineData("/connect/authorize?x=1\r\nLocation: https://evil.example.com")]
    public void ReturnUrl_RejectsEverythingElse(string? url)
    {
        Assert.False(OAuthReturnUrl.IsAllowed(url));
        Assert.Null(OAuthReturnUrl.Sanitize(url));
    }

    [Fact]
    public void ReturnUrl_RejectsOverlongValues()
    {
        Assert.False(OAuthReturnUrl.IsAllowed("/connect/authorize?" + new string('a', 5000)));
    }
}

using System.Security.Claims;
using LF.AppDomain.Models.User.Enums;
using LF.Application.ModelDto.User;
using LF.Application.Services.OAuth;
using LF.WebApi.Endpoints;
using LF.WebApi.Models.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.WebApiTests.Endpoints;

public class OAuthEndpointsTests
{
    private const string ClientId = "client-1";
    private const string McpResource = "http://localhost:5310/mcp";

    private sealed class FakeAuthenticationService(Dictionary<string, ClaimsPrincipal> principals) : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) =>
            Task.FromResult(scheme is not null && principals.TryGetValue(scheme, out var principal)
                ? AuthenticateResult.Success(new AuthenticationTicket(principal, scheme))
                : AuthenticateResult.NoResult());

        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
    }

    private sealed class FakeOAuthUserService(params UserDto[] authors) : IOAuthUserService
    {
        public Task<UserDto?> FindCourseAuthorAsync(int userId) => Task.FromResult(authors.FirstOrDefault(a => a.Id == userId));
    }

    private sealed class FakeConsentStore(string? authorizationId) : IOAuthConsentStore
    {
        public IReadOnlyList<string>? RequestedScopes { get; private set; }

        public Task<string?> FindConsentAsync(int userId, string clientId, IReadOnlyList<string> scopes, CancellationToken cancellationToken = default)
        {
            RequestedScopes = scopes;
            return Task.FromResult(authorizationId);
        }

        public Task<string?> GrantConsentAsync(int userId, string clientId, IReadOnlyList<string> scopes, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>("granted");
    }

    private static readonly UserDto Author = new() { Id = 7, Email = "author@example.com", FirstName = "Ann", LastName = "Author", Role = UserRole.CourseCreator };

    private static ClaimsPrincipal Session(int userId) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "jwt"));

    private static HttpContext CreateContext(OpenIddictRequest request, string query, Dictionary<string, ClaimsPrincipal> principals)
    {
        var services = new ServiceCollection()
            .AddSingleton<IAuthenticationService>(new FakeAuthenticationService(principals))
            .BuildServiceProvider();

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.QueryString = new QueryString(query);
        context.Features.Set(new OpenIddictServerAspNetCoreFeature
        {
            Transaction = new OpenIddictServerTransaction { Request = request },
        });
        return context;
    }

    private static Task<IResult> AuthorizeAsync(HttpContext context, FakeConsentStore consent, params UserDto[] authors) =>
        OAuthEndpoints.AuthorizeAsync(
            context,
            new FakeOAuthUserService(authors),
            consent,
            Options.Create(new OAuthServerOptions { McpResourceUrl = McpResource }),
            NullLogger<OAuthEndpoints>.Instance,
            TestContext.Current.CancellationToken);

    private static OpenIddictRequest Request(string? scope = null, string? prompt = null)
    {
        var request = new OpenIddictRequest { ClientId = ClientId, Scope = scope, Prompt = prompt };
        return request;
    }

    private static string? ErrorOf(IResult result) =>
        Assert.IsType<ForbidHttpResult>(result).Properties!.Items[OpenIddictServerAspNetCoreConstants.Properties.Error];

    [Fact]
    public async Task Authorize_SignedOut_RedirectsToLoginWithTheAuthorizeUrl()
    {
        var context = CreateContext(Request(), "?client_id=client-1&state=abc", []);

        var result = await AuthorizeAsync(context, new FakeConsentStore("auth-1"), Author);

        var redirect = Assert.IsType<RedirectHttpResult>(result);
        Assert.Equal("/login?returnUrl=" + Uri.EscapeDataString("/connect/authorize?client_id=client-1&state=abc"), redirect.Url);
    }

    [Fact]
    public async Task Authorize_SignedOutWithPromptNone_ReturnsLoginRequired()
    {
        var context = CreateContext(Request(prompt: "none"), "?prompt=none", []);

        var result = await AuthorizeAsync(context, new FakeConsentStore("auth-1"), Author);

        Assert.Equal(Errors.LoginRequired, ErrorOf(result));
    }

    [Fact]
    public async Task Authorize_UserWhoIsNotACourseAuthor_IsDenied()
    {
        var context = CreateContext(Request(), "", new() { [JwtBearerDefaults.AuthenticationScheme] = Session(99) });

        var result = await AuthorizeAsync(context, new FakeConsentStore("auth-1"), Author);

        Assert.Equal(Errors.AccessDenied, ErrorOf(result));
    }

    [Fact]
    public async Task Authorize_WithoutConsent_RedirectsToTheConsentPage()
    {
        var context = CreateContext(Request(), "?client_id=client-1", new() { [JwtBearerDefaults.AuthenticationScheme] = Session(Author.Id) });

        var result = await AuthorizeAsync(context, new FakeConsentStore(null), Author);

        Assert.Equal("/oauth/consent?client_id=client-1", Assert.IsType<RedirectHttpResult>(result).Url);
    }

    [Fact]
    public async Task Authorize_WithoutConsentAfterDeny_ReturnsAccessDenied()
    {
        var request = Request();
        request["lf_consent"] = "denied";
        var context = CreateContext(request, "", new() { [JwtBearerDefaults.AuthenticationScheme] = Session(Author.Id) });

        var result = await AuthorizeAsync(context, new FakeConsentStore(null), Author);

        Assert.Equal(Errors.AccessDenied, ErrorOf(result));
    }

    [Fact]
    public async Task Authorize_DenyWithAnEarlierApproval_StillReturnsAccessDenied()
    {
        var request = Request();
        request["lf_consent"] = "denied";
        var context = CreateContext(request, "", new() { [JwtBearerDefaults.AuthenticationScheme] = Session(Author.Id) });

        var result = await AuthorizeAsync(context, new FakeConsentStore("auth-1"), Author);

        Assert.Equal(Errors.AccessDenied, ErrorOf(result));
    }

    [Fact]
    public async Task Authorize_WithoutConsentAndPromptNone_ReturnsConsentRequired()
    {
        var context = CreateContext(Request(prompt: "none"), "", new() { [JwtBearerDefaults.AuthenticationScheme] = Session(Author.Id) });

        var result = await AuthorizeAsync(context, new FakeConsentStore(null), Author);

        Assert.Equal(Errors.ConsentRequired, ErrorOf(result));
    }

    [Fact]
    public async Task Authorize_WithConsent_IssuesCodeForTheMcpResourceWithTheCurrentRole()
    {
        var consent = new FakeConsentStore("auth-1");
        var context = CreateContext(Request(scope: "courses:read"), "", new() { [JwtBearerDefaults.AuthenticationScheme] = Session(Author.Id) });

        var result = await AuthorizeAsync(context, consent, Author);

        var signIn = Assert.IsType<SignInHttpResult>(result);
        Assert.Equal(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, signIn.AuthenticationScheme);
        Assert.Equal("7", signIn.Principal.GetClaim(Claims.Subject));
        Assert.Equal("CourseCreator", signIn.Principal.GetClaim(Claims.Role));
        Assert.Equal("auth-1", signIn.Principal.GetAuthorizationId());
        Assert.Equal([McpResource], signIn.Principal.GetResources());
        Assert.Equal(["courses:read", Scopes.OfflineAccess], signIn.Principal.GetScopes());
        Assert.Equal(["courses:read", Scopes.OfflineAccess], consent.RequestedScopes);
    }

    [Fact]
    public async Task Exchange_SubjectNoLongerAnAuthor_ReturnsInvalidGrant()
    {
        var granted = new ClaimsPrincipal(new ClaimsIdentity("oi").SetClaim(Claims.Subject, "99"));
        var context = CreateContext(
            new OpenIddictRequest { GrantType = GrantTypes.RefreshToken },
            "",
            new() { [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme] = granted });

        var result = await OAuthEndpoints.ExchangeAsync(context, new FakeOAuthUserService(Author), NullLogger<OAuthEndpoints>.Instance);

        Assert.Equal(Errors.InvalidGrant, ErrorOf(result));
    }

    [Fact]
    public async Task Exchange_Author_ReissuesWithTheGrantedScopesAndResources()
    {
        var identity = new ClaimsIdentity("oi").SetClaim(Claims.Subject, "7");
        identity.SetScopes("courses:write", Scopes.OfflineAccess).SetResources(McpResource);
        var context = CreateContext(
            new OpenIddictRequest { GrantType = GrantTypes.AuthorizationCode },
            "",
            new() { [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme] = new ClaimsPrincipal(identity) });

        var result = await OAuthEndpoints.ExchangeAsync(context, new FakeOAuthUserService(Author), NullLogger<OAuthEndpoints>.Instance);

        var signIn = Assert.IsType<SignInHttpResult>(result);
        Assert.Equal(["courses:write", Scopes.OfflineAccess], signIn.Principal.GetScopes());
        Assert.Equal([McpResource], signIn.Principal.GetResources());
    }

    [Theory]
    [InlineData(new string[0], new[] { "courses:read", "courses:write", "offline_access" })]
    [InlineData(new[] { "courses:read" }, new[] { "courses:read", "offline_access" })]
    [InlineData(new[] { "courses:write", "openid", "courses:write" }, new[] { "courses:write", "offline_access" })]
    [InlineData(new[] { "profile" }, new[] { "courses:read", "courses:write", "offline_access" })]
    public void GrantedScopes_KeepsCourseScopesAndAlwaysAddsOfflineAccess(string[] requested, string[] expected)
    {
        Assert.Equal(expected, OAuthEndpoints.GrantedScopes(requested));
    }
}

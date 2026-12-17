using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using LF.Application.Common.OAuth;
using LF.Infrastructure;
using LF.WebApi.Models.Options;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.WebApi.Auth;

// OpenIddict authorization server for MCP clients (authorization code + PKCE, refresh tokens).
// It only adds its own scheme: the app's JWT/Cookie/OIDC schemes and their defaults are untouched.
public static class OAuthServerSetup
{
    public const string AuthorizationPath = "/connect/authorize";
    public const string TokenPath = "/connect/token";
    public const string RegistrationPath = "/connect/register";
    public const string ConsentPath = "/oauth/consent";

    // Added to the authorize URL by the consent page when the user clicks Deny ("denied"). It can only
    // turn a request into an access_denied response, so a forged one is harmless.
    public const string ConsentDecisionParameter = "lf_consent";

    public static IServiceCollection AddOAuthServer(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<OAuthServerOptions>()
            .BindConfiguration(OAuthServerOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var options = configuration.GetSection(OAuthServerOptions.SectionName).Get<OAuthServerOptions>()
            ?? throw new InvalidOperationException("OAuthServer configuration is missing.");

        services.AddInfrastructureOpenIddictStores()
            .AddServer(server =>
            {
                server.SetAuthorizationEndpointUris(AuthorizationPath.TrimStart('/'))
                    .SetTokenEndpointUris(TokenPath.TrimStart('/'))
                    .SetConfigurationEndpointUris(".well-known/oauth-authorization-server", ".well-known/openid-configuration");

                if (!string.IsNullOrWhiteSpace(options.Issuer))
                    server.SetIssuer(new Uri(options.Issuer, UriKind.Absolute));

                server.AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .RequireProofKeyForCodeExchange();

                server.RegisterScopes([.. OAuthScopes.All, Scopes.OfflineAccess]);
                server.RegisterResources(options.McpResourceUrl);

                server.SetAccessTokenLifetime(TimeSpan.FromMinutes(options.AccessTokenLifetimeMinutes))
                    .SetRefreshTokenLifetime(TimeSpan.FromDays(options.RefreshTokenLifetimeDays));

                // LF.McpServer validates access tokens locally against the published signing keys.
                server.DisableAccessTokenEncryption();
                AddCredentials(server, options, environment);

                server.Configure(o => o.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));

                server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(handler =>
                    handler.UseInlineHandler(context =>
                    {
                        // Dynamic client registration (RFC 7591) is served by OAuthEndpoints, not OpenIddict.
                        if (context.BaseUri is not null)
                            context.Metadata["registration_endpoint"] = new Uri(context.BaseUri, RegistrationPath.TrimStart('/')).AbsoluteUri;

                        // Registered clients are public (PKCE, no secret).
                        if (!context.TokenEndpointAuthenticationMethods.Contains(ClientAuthenticationMethods.None))
                            context.TokenEndpointAuthenticationMethods.Add(ClientAuthenticationMethods.None);

                        return default;
                    }));

                var aspNetCore = server.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough();

                if (environment.IsDevelopment() || options.AllowInsecureHttp)
                    aspNetCore.DisableTransportSecurityRequirement();
            });

        return services;
    }

    public const string RegistrationRateLimitPolicy = "oauth-registration";

    // Registration is anonymous by design (RFC 7591), so it is throttled per client IP.
    public static IServiceCollection AddOAuthRegistrationRateLimiter(this IServiceCollection services, IConfiguration configuration)
    {
        var perHour = configuration.GetSection(OAuthServerOptions.SectionName).Get<OAuthServerOptions>()?.RegistrationsPerHour
            ?? new OAuthServerOptions().RegistrationsPerHour;

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RegistrationRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = perHour,
                        Window = TimeSpan.FromHours(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }

    private static void AddCredentials(OpenIddictServerBuilder server, OAuthServerOptions options, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(options.SigningCertificatePath) && !string.IsNullOrWhiteSpace(options.EncryptionCertificatePath))
        {
            server.AddSigningCertificate(X509CertificateLoader.LoadPkcs12FromFile(options.SigningCertificatePath, options.SigningCertificatePassword))
                .AddEncryptionCertificate(X509CertificateLoader.LoadPkcs12FromFile(options.EncryptionCertificatePath, options.EncryptionCertificatePassword));
        }
        else if (environment.IsDevelopment())
        {
            server.AddDevelopmentSigningCertificate()
                .AddDevelopmentEncryptionCertificate();
        }
        else
        {
            Serilog.Log.Warning("OAuthServer: no signing/encryption certificates configured; using ephemeral keys, so MCP tokens stop working on every restart");
            server.AddEphemeralSigningKey()
                .AddEphemeralEncryptionKey();
        }
    }
}

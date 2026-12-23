namespace LF.McpServer.Auth;

// In Docker the public issuer URL (what browsers and the "iss" claim use) isn't reachable from inside
// the container, so discovery and JWKS requests to it are sent to lf-webapi's internal address instead.
// Host is set to the public issuer because production forwarded-headers trust X-Forwarded-Proto only:
// without that Host, OpenIddict advertises jwks_uri on lf-webapi's internal name and the next fetch
// tries TLS against the plain-HTTP backchannel. X-Forwarded-Proto keeps an https issuer valid.
internal sealed class IssuerBackchannelHandler(Uri issuer, Uri backchannel) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri && ShouldRewrite(uri))
        {
            request.RequestUri = new UriBuilder(uri)
            {
                Scheme = backchannel.Scheme,
                Host = backchannel.Host,
                Port = backchannel.Port,
            }.Uri;
            request.Headers.Host = issuer.Authority;
            request.Headers.Remove("X-Forwarded-Proto");
            request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", issuer.Scheme);
        }

        return base.SendAsync(request, cancellationToken);
    }

    internal bool IsUnderIssuer(Uri uri) =>
        Uri.Compare(uri, issuer, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    internal bool IsBackchannel(Uri uri) =>
        uri.Host.Equals(backchannel.Host, StringComparison.OrdinalIgnoreCase) && uri.Port == backchannel.Port;

    private bool ShouldRewrite(Uri uri) => IsUnderIssuer(uri) || IsBackchannel(uri);
}

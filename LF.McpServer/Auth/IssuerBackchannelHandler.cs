namespace LF.McpServer.Auth;

// In Docker the public issuer URL (what browsers and the "iss" claim use) isn't reachable from inside
// the container, so discovery and JWKS requests to it are sent to lf-webapi's internal address instead.
// X-Forwarded-Proto keeps an https issuer valid: lf-webapi trusts forwarded headers in production and
// its OAuth endpoints refuse plain-HTTP requests otherwise.
internal sealed class IssuerBackchannelHandler(Uri issuer, Uri backchannel) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri && IsUnderIssuer(uri))
        {
            request.RequestUri = new UriBuilder(uri)
            {
                Scheme = backchannel.Scheme,
                Host = backchannel.Host,
                Port = backchannel.Port,
            }.Uri;
            request.Headers.Remove("X-Forwarded-Proto");
            request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", issuer.Scheme);
        }

        return base.SendAsync(request, cancellationToken);
    }

    internal bool IsUnderIssuer(Uri uri) =>
        Uri.Compare(uri, issuer, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
}

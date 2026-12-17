namespace LF.WebApi.Auth;

// After a login started from the OAuth authorize endpoint, the user is sent back there. Only that
// local path is accepted, so the parameter can't be turned into an open redirect.
public static class OAuthReturnUrl
{
    public const string PropertiesKey = "oauth_return_url";

    public static bool IsAllowed(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Length > 4096)
            return false;

        if (returnUrl.Any(c => char.IsControl(c) || c == '\\'))
            return false;

        return returnUrl == OAuthServerSetup.AuthorizationPath
            || returnUrl.StartsWith(OAuthServerSetup.AuthorizationPath + "?", StringComparison.Ordinal);
    }

    public static string? Sanitize(string? returnUrl) => IsAllowed(returnUrl) ? returnUrl : null;
}

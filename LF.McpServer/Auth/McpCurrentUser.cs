using System.Security.Claims;
using LF.AppDomain.Models.User.Enums;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.McpServer.Auth;

public interface IMcpCurrentUser
{
    int UserId { get; }
    bool IsAdmin { get; }
}

// The token's subject. Tools only run behind the CourseAuthor policy, so a missing subject is a bug.
internal sealed class McpCurrentUser(IHttpContextAccessor httpContextAccessor) : IMcpCurrentUser
{
    private ClaimsPrincipal User => httpContextAccessor.HttpContext?.User
        ?? throw new InvalidOperationException("MCP tools run only inside an HTTP request.");

    public int UserId => int.TryParse(User.GetClaim(Claims.Subject), out var id)
        ? id
        : throw new InvalidOperationException("The access token has no numeric subject.");

    public bool IsAdmin => User.HasClaim(Claims.Role, nameof(UserRole.Admin));
}

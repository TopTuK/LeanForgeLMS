namespace LF.Application.Common.OAuth;

// Scopes shared by the authorization server (LF.WebApi) and the resource server (LF.McpServer).
public static class OAuthScopes
{
    public const string CoursesRead = "courses:read";
    public const string CoursesWrite = "courses:write";

    public static IReadOnlyList<string> All { get; } = [CoursesRead, CoursesWrite];
}

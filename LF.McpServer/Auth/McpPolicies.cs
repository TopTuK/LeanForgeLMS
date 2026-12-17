using LF.Application.Common.OAuth;
using Microsoft.AspNetCore.Authorization;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.McpServer.Auth;

public static class McpPolicies
{
    public const string CourseAuthor = "CourseAuthor";
    public const string CoursesRead = OAuthScopes.CoursesRead;
    public const string CoursesWrite = OAuthScopes.CoursesWrite;

    public static AuthorizationBuilder AddMcpPolicies(this AuthorizationBuilder builder) => builder
        .AddPolicy(CourseAuthor, policy => policy
            .RequireAuthenticatedUser()
            .RequireClaim(Claims.Role, CourseAuthorRoles.Names))
        .AddPolicy(CoursesRead, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.HasScope(OAuthScopes.CoursesRead)))
        .AddPolicy(CoursesWrite, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.HasScope(OAuthScopes.CoursesWrite)));
}

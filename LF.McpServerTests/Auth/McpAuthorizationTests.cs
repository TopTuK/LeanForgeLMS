using System.Reflection;
using System.Security.Claims;
using LF.McpServer.Auth;
using LF.McpServer.Tools;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LF.McpServerTests.Auth;

public class McpAuthorizationTests
{
    private static IAuthorizationService CreateAuthorizationService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationBuilder().AddMcpPolicies();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal User(string role, params string[] scopes)
    {
        var identity = new ClaimsIdentity("OpenIddict.Validation.AspNetCore", Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, "42").SetClaim(Claims.Role, role).SetScopes(scopes);
        return new ClaimsPrincipal(identity);
    }

    [Theory]
    [InlineData("Instructor", true)]
    [InlineData("CourseCreator", true)]
    [InlineData("Admin", true)]
    [InlineData("Student", false)]
    public async Task CourseAuthorPolicy_AllowsOnlyAuthorRoles(string role, bool allowed)
    {
        var result = await CreateAuthorizationService().AuthorizeAsync(User(role, "courses:read"), McpPolicies.CourseAuthor);

        Assert.Equal(allowed, result.Succeeded);
    }

    [Theory]
    [InlineData(McpPolicies.CoursesRead, new[] { "courses:read" }, true)]
    [InlineData(McpPolicies.CoursesRead, new[] { "courses:write" }, false)]
    [InlineData(McpPolicies.CoursesWrite, new[] { "courses:write" }, true)]
    [InlineData(McpPolicies.CoursesWrite, new[] { "courses:read", "offline_access" }, false)]
    public async Task ScopePolicies_RequireTheirScope(string policy, string[] scopes, bool allowed)
    {
        var result = await CreateAuthorizationService().AuthorizeAsync(User("CourseCreator", scopes), policy);

        Assert.Equal(allowed, result.Succeeded);
    }

    [Fact]
    public async Task Policies_RejectAnonymousUsers()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        var result = await CreateAuthorizationService().AuthorizeAsync(anonymous, McpPolicies.CoursesRead);

        Assert.False(result.Succeeded);
    }

    [Theory]
    [InlineData(typeof(CourseReadTools), McpPolicies.CoursesRead)]
    [InlineData(typeof(CourseWriteTools), McpPolicies.CoursesWrite)]
    public void ToolClasses_RequireTheirScopePolicy(Type toolType, string policy)
    {
        var attribute = toolType.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(policy, attribute.Policy);
    }

    [Fact]
    public void WriteTools_AreNotMarkedReadOnly_AndReadToolsAre()
    {
        static IEnumerable<McpServerToolAttribute> Tools(Type type) =>
            type.GetMethods().Select(m => m.GetCustomAttribute<McpServerToolAttribute>()).OfType<McpServerToolAttribute>();

        Assert.All(Tools(typeof(CourseReadTools)), t => Assert.True(t.ReadOnly));
        Assert.All(Tools(typeof(CourseWriteTools)), t => Assert.False(t.ReadOnly));
        Assert.Equal(
            ["add_chapter", "add_lesson", "append_lesson_parts", "rename_chapter", "replace_lesson_parts", "update_lesson"],
            Tools(typeof(CourseWriteTools)).Select(t => t.Name).Order());
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("CourseCreator", false)]
    public void McpCurrentUser_ReadsSubjectAndAdminRole(string role, bool isAdmin)
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = User(role) } };

        var currentUser = new McpCurrentUser(accessor);

        Assert.Equal(42, currentUser.UserId);
        Assert.Equal(isAdmin, currentUser.IsAdmin);
    }

    [Fact]
    public void McpCurrentUser_WithoutSubject_Throws()
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };

        Assert.Throws<InvalidOperationException>(() => new McpCurrentUser(accessor).UserId);
    }
}

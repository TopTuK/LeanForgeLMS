using LF.AppDomain.Models.User.Enums;

namespace LF.Application.Common.OAuth;

// The roles allowed to author courses — the same set as LF.WebApi's "CourseCreatorOrAdmin" policy.
public static class CourseAuthorRoles
{
    public static IReadOnlyList<UserRole> All { get; } = [UserRole.Instructor, UserRole.CourseCreator, UserRole.Admin];

    public static IReadOnlyList<string> Names { get; } = [.. All.Select(r => r.ToString())];

    public static bool Contains(UserRole role) => All.Contains(role);
}

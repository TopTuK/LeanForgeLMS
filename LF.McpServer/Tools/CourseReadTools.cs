using System.ComponentModel;
using LF.Application.ModelDto.Course;
using LF.Application.Services.CourseAuthoring;
using LF.McpServer.Auth;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;

namespace LF.McpServer.Tools;

[McpServerToolType]
[Authorize(Policy = McpPolicies.CoursesRead)]
public sealed class CourseReadTools(ICourseContentAuthoringService authoring, IMcpCurrentUser currentUser)
{
    private const int MaxPageSize = 50;

    // The course service computes the offset as (page - 1) * pageSize in int32.
    private const int MaxPage = int.MaxValue / MaxPageSize;

    [McpServerTool(Name = "list_my_courses", Title = "List my courses", ReadOnly = true, Idempotent = true, Destructive = false)]
    [Description("Lists the courses you created (every course for admins), newest first.")]
    public async Task<CourseListResponse> ListMyCoursesAsync(
        [Description("1-based page number.")] int page = 1,
        [Description("Courses per page, 1-50.")] int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        if (page > MaxPage)
            throw new ModelContextProtocol.McpException($"page must be at most {MaxPage}.");

        var result = await CourseToolErrors.RunAsync<PagedCoursesDto>(
            async () => await authoring.ListCoursesAsync(page, pageSize, currentUser.UserId, currentUser.IsAdmin),
            "No courses found.");
        return new CourseListResponse([.. result.Items.Select(CourseToolMapping.ToListItem)], result.TotalCount, page, pageSize);
    }

    [McpServerTool(Name = "get_course", Title = "Get course outline", ReadOnly = true, Idempotent = true, Destructive = false)]
    [Description("Returns a course's details and its chapters and lessons in order, with the part types of each lesson. Use get_lesson for a lesson's content.")]
    public async Task<CourseOutlineResponse> GetCourseAsync([Description("The course id.")] int courseId)
    {
        var course = await CourseToolErrors.RunAsync(
            () => authoring.GetCourseAsync(courseId, currentUser.UserId, currentUser.IsAdmin),
            $"Course {courseId} was not found.");
        return CourseToolMapping.ToOutline(course);
    }

    [McpServerTool(Name = "get_lesson", Title = "Get lesson content", ReadOnly = true, Idempotent = true, Destructive = false)]
    [Description("Returns one lesson with all of its parts in the same shape replace_lesson_parts accepts, including the storage object ids of uploaded media.")]
    public async Task<LessonResponse> GetLessonAsync(
        [Description("The course id.")] int courseId,
        [Description("The lesson id.")] int lessonId)
    {
        var course = await CourseToolErrors.RunAsync(
            () => authoring.GetCourseAsync(courseId, currentUser.UserId, currentUser.IsAdmin),
            $"Course {courseId} was not found.");
        return CourseToolMapping.FindLesson(course, lessonId)
            ?? throw new ModelContextProtocol.McpException($"Lesson {lessonId} was not found in course {courseId}.");
    }

    [McpServerTool(Name = "list_categories", Title = "List course categories", ReadOnly = true, Idempotent = true, Destructive = false)]
    [Description("Lists the course categories.")]
    public async Task<IReadOnlyList<CategoryItem>> ListCategoriesAsync()
    {
        var categories = await authoring.ListCategoriesAsync();
        return [.. categories.Select(c => new CategoryItem(c.Id, c.Name, c.IsDefault))];
    }

    [McpServerTool(Name = "get_lesson_part_schema", Title = "Lesson part rules", ReadOnly = true, Idempotent = true, Destructive = false)]
    [Description("Explains each lesson part type and which fields it needs. Read this before writing lesson parts.")]
    public static string GetLessonPartSchema() => LessonPartSchema.Text;
}

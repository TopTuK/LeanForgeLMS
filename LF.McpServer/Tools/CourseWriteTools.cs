using System.ComponentModel;
using LF.Application.ModelDto.Course;
using LF.Application.Services.CourseAuthoring;
using LF.McpServer.Auth;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LF.McpServer.Tools;

[McpServerToolType]
[Authorize(Policy = McpPolicies.CoursesWrite)]
public sealed class CourseWriteTools(ICourseContentAuthoringService authoring, IMcpCurrentUser currentUser)
{
    [McpServerTool(Name = "add_chapter", Title = "Add chapter", Destructive = false, Idempotent = false)]
    [Description("Adds a chapter at the end of a course. Returns the new chapter id and the updated outline.")]
    public async Task<ChapterWriteResponse> AddChapterAsync(
        [Description("The course id.")] int courseId,
        [Description("Chapter title.")] string title)
    {
        var before = await GetCourseAsync(courseId);
        var known = before.Chapters.Select(c => c.Id).ToHashSet();

        var course = await CourseToolErrors.RunAsync(
            () => authoring.AddChapterAsync(courseId, title, currentUser.UserId, currentUser.IsAdmin),
            $"Course {courseId} was not found.");

        var chapter = course.Chapters.Where(c => !known.Contains(c.Id)).MaxBy(c => c.SortOrder)
            ?? throw new McpException("The chapter was added but could not be found; call get_course.");
        return new ChapterWriteResponse(courseId, chapter.Id, CourseToolMapping.ToOutline(course));
    }

    [McpServerTool(Name = "rename_chapter", Title = "Rename chapter", Destructive = false, Idempotent = true)]
    [Description("Renames a chapter.")]
    public async Task<ChapterWriteResponse> RenameChapterAsync(
        [Description("The course id.")] int courseId,
        [Description("The chapter id.")] int chapterId,
        [Description("New chapter title.")] string title)
    {
        var course = await CourseToolErrors.RunAsync(
            () => authoring.RenameChapterAsync(courseId, chapterId, title, currentUser.UserId, currentUser.IsAdmin),
            $"Chapter {chapterId} was not found in course {courseId}.");
        return new ChapterWriteResponse(courseId, chapterId, CourseToolMapping.ToOutline(course));
    }

    [McpServerTool(Name = "add_lesson", Title = "Add lesson", Destructive = false, Idempotent = false)]
    [Description("Adds a lesson at the end of a chapter, with its parts, in one save. If any part is rejected nothing is created, so fix the parts and call add_lesson again.")]
    public async Task<LessonWriteResponse> AddLessonAsync(
        [Description("The course id.")] int courseId,
        [Description("The chapter id.")] int chapterId,
        [Description("Lesson title.")] string title,
        [Description("The lesson parts, in order. See get_lesson_part_schema.")] IReadOnlyList<McpLessonPart>? parts = null,
        [Description("Whether visitors can open this lesson before enrolling.")] bool includeInPreview = false)
    {
        var inputs = LessonPartInputMapper.ToDtos(parts);
        var dto = new AddLessonDto { Title = title, IncludeInPreview = includeInPreview };

        var added = await CourseToolErrors.RunAsync(
            () => authoring.AddLessonAsync(courseId, chapterId, dto, inputs, currentUser.UserId, currentUser.IsAdmin),
            $"Chapter {chapterId} was not found in course {courseId}.");
        return ToWriteResponse(added.Course, added.LessonId);
    }

    [McpServerTool(Name = "update_lesson", Title = "Update lesson", Destructive = false, Idempotent = true)]
    [Description("Changes a lesson's title and preview flag. Its parts are left unchanged.")]
    public async Task<LessonWriteResponse> UpdateLessonAsync(
        [Description("The course id.")] int courseId,
        [Description("The chapter id.")] int chapterId,
        [Description("The lesson id.")] int lessonId,
        [Description("Lesson title.")] string title,
        [Description("Whether visitors can open this lesson before enrolling.")] bool includeInPreview = false)
    {
        var course = await CourseToolErrors.RunAsync(
            () => authoring.UpdateLessonDetailsAsync(courseId, chapterId, lessonId, title, includeInPreview, currentUser.UserId, currentUser.IsAdmin),
            $"Lesson {lessonId} was not found in chapter {chapterId}.");
        return ToWriteResponse(course, lessonId);
    }

    [McpServerTool(Name = "replace_lesson_parts", Title = "Replace lesson parts", Destructive = true, Idempotent = true)]
    [Description("Replaces every part of a lesson with the given list. Parts left out are deleted, so read the lesson with get_lesson first and send the full list.")]
    public async Task<LessonWriteResponse> ReplaceLessonPartsAsync(
        [Description("The course id.")] int courseId,
        [Description("The chapter id.")] int chapterId,
        [Description("The lesson id.")] int lessonId,
        [Description("The complete new list of parts, in order. An empty list deletes every part. See get_lesson_part_schema.")] IReadOnlyList<McpLessonPart>? parts)
    {
        // The binder does not enforce the schema's non-null rule, and treating null as [] would wipe the lesson.
        if (parts is null)
            throw new McpException("parts is required. Send [] to delete every part.");

        var inputs = LessonPartInputMapper.ToDtos(parts);
        var course = await CourseToolErrors.RunAsync(
            () => authoring.ReplaceLessonPartsAsync(courseId, chapterId, lessonId, inputs, currentUser.UserId, currentUser.IsAdmin),
            $"Lesson {lessonId} was not found in chapter {chapterId}.");
        return ToWriteResponse(course, lessonId);
    }

    [McpServerTool(Name = "append_lesson_parts", Title = "Append lesson parts", Destructive = false, Idempotent = false)]
    [Description("Adds parts to the end of a lesson and keeps its existing parts.")]
    public async Task<LessonWriteResponse> AppendLessonPartsAsync(
        [Description("The course id.")] int courseId,
        [Description("The chapter id.")] int chapterId,
        [Description("The lesson id.")] int lessonId,
        [Description("The parts to add, in order. See get_lesson_part_schema.")] IReadOnlyList<McpLessonPart>? parts)
    {
        var inputs = LessonPartInputMapper.ToDtos(parts);
        if (inputs.Count == 0)
            throw new McpException("Give at least one part to append.");

        var course = await CourseToolErrors.RunAsync(
            () => authoring.AppendLessonPartsAsync(courseId, chapterId, lessonId, inputs, currentUser.UserId, currentUser.IsAdmin),
            $"Lesson {lessonId} was not found in chapter {chapterId}.");
        return ToWriteResponse(course, lessonId);
    }

    private Task<CourseDetailDto> GetCourseAsync(int courseId) => CourseToolErrors.RunAsync(
        () => authoring.GetCourseAsync(courseId, currentUser.UserId, currentUser.IsAdmin),
        $"Course {courseId} was not found.");

    private static LessonWriteResponse ToWriteResponse(CourseDetailDto course, int lessonId)
    {
        var lesson = CourseToolMapping.FindLesson(course, lessonId)
            ?? throw new McpException($"Lesson {lessonId} was saved but could not be read back; call get_course.");
        return new LessonWriteResponse(course.Id, lesson.ChapterId, lessonId, lesson);
    }
}

using LF.AppDomain.Models.Course.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Application.Services.Course;
using Microsoft.Extensions.Logging;

namespace LF.Application.Services.CourseAuthoring;

internal sealed class CourseContentAuthoringService(
    ILogger<CourseContentAuthoringService> logger,
    IGrpcCourseService grpcCourseService) : ICourseContentAuthoringService
{
    public Task<PagedCoursesDto> ListCoursesAsync(int page, int pageSize, int actingUserId, bool isAdmin)
        => grpcCourseService.ListCoursesAsync(page, pageSize, actingUserId, isAdmin);

    public Task<CourseDetailDto?> GetCourseAsync(int courseId, int actingUserId, bool isAdmin)
        => grpcCourseService.GetCourseAsync(courseId, actingUserId, isAdmin);

    public Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync()
        => grpcCourseService.ListCategoriesAsync();

    public Task<CourseDetailDto?> AddChapterAsync(int courseId, string title, int actingUserId, bool isAdmin)
        => grpcCourseService.AddChapterAsync(courseId, title, actingUserId, isAdmin);

    public Task<CourseDetailDto?> RenameChapterAsync(int courseId, int chapterId, string title, int actingUserId, bool isAdmin)
        => grpcCourseService.RenameChapterAsync(courseId, chapterId, title, actingUserId, isAdmin);

    public async Task<AddedLessonDto?> AddLessonAsync(int courseId, int chapterId, AddLessonDto dto,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
    {
        var course = await grpcCourseService.AddLessonAsync(courseId, chapterId, dto, actingUserId, isAdmin);
        if (course is null)
            return null;

        // Chapter.AddLesson appends, so the new lesson is the chapter's last one.
        var lessonId = course.Chapters
            .Single(c => c.Id == chapterId)
            .Lessons
            .MaxBy(l => l.SortOrder)!
            .Id;

        logger.LogInformation("CourseContentAuthoringService::AddLessonAsync: added lesson {LessonId} to course {CourseId} chapter {ChapterId} for user {ActingUserId}",
            lessonId, courseId, chapterId, actingUserId);

        if (parts.Count == 0)
            return new AddedLessonDto { LessonId = lessonId, Course = course };

        try
        {
            var withParts = await grpcCourseService.ReplaceLessonPartsAsync(courseId, chapterId, lessonId, parts, actingUserId, isAdmin);
            return new AddedLessonDto { LessonId = lessonId, Course = withParts ?? course };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            logger.LogWarning("CourseContentAuthoringService::AddLessonAsync: parts for new lesson {LessonId} in course {CourseId} were rejected: {Reason}",
                lessonId, courseId, ex.Message);
            throw new LessonPartsRejectedException(lessonId, ex.Message, ex);
        }
    }

    public Task<CourseDetailDto?> UpdateLessonAsync(int courseId, int chapterId, int lessonId, UpdateLessonDto dto, int actingUserId, bool isAdmin)
        => grpcCourseService.UpdateLessonAsync(courseId, chapterId, lessonId, dto, actingUserId, isAdmin);

    public Task<CourseDetailDto?> ReplaceLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
        => grpcCourseService.ReplaceLessonPartsAsync(courseId, chapterId, lessonId, parts, actingUserId, isAdmin);

    public async Task<CourseDetailDto?> AppendLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
    {
        var course = await grpcCourseService.GetCourseAsync(courseId, actingUserId, isAdmin);
        var lesson = course?.Chapters.FirstOrDefault(c => c.Id == chapterId)?.Lessons.FirstOrDefault(l => l.Id == lessonId);
        if (lesson is null)
            return null;

        IReadOnlyList<ReplaceLessonPartInputDto> combined =
            [.. lesson.Parts.OrderBy(p => p.SortOrder).Select(ToInput), .. parts];

        return await grpcCourseService.ReplaceLessonPartsAsync(courseId, chapterId, lessonId, combined, actingUserId, isAdmin);
    }

    // ReplaceParts rebuilds every part, so the current ones are sent back exactly as they are stored.
    internal static ReplaceLessonPartInputDto ToInput(LessonPartDto part) => new()
    {
        PartType = part.PartType,
        Html = part.Html,
        StorageObjectId = part.PartType == LessonPartType.Image && part.Files.Count > 0 ? null : part.StorageObjectId,
        QuizQuestions = part.QuizQuestions.Count == 0 ? null :
        [
            .. part.QuizQuestions.OrderBy(q => q.SortOrder).Select(q => new QuizQuestionInputDto
            {
                Text = q.Text,
                QuestionType = q.QuestionType,
                SortOrder = q.SortOrder,
                Options = [.. q.Options.OrderBy(o => o.SortOrder).Select(o => new QuizOptionInputDto
                {
                    Text = o.Text,
                    IsCorrect = o.IsCorrect,
                    SortOrder = o.SortOrder,
                })],
            }),
        ],
        QuizPassThresholdPercent = part.QuizPassThresholdPercent,
        Files = part.Files.Count == 0 ? null :
            [.. part.Files.OrderBy(f => f.SortOrder).Select(f => new LessonPartFileInputDto { FileName = f.FileName, StorageObjectId = f.StorageObjectId })],
        Cards = part.Cards.Count == 0 ? null :
            [.. part.Cards.OrderBy(c => c.SortOrder).Select(c => new LessonCardInputDto { Title = c.Title, Description = c.Description })],
        Tabs = part.Tabs.Count == 0 ? null :
            [.. part.Tabs.OrderBy(t => t.SortOrder).Select(t => new LessonTabInputDto { Title = t.Title, Text = t.Text })],
    };
}

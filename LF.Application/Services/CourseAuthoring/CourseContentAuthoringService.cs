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
        var added = await grpcCourseService.AddLessonWithPartsAsync(courseId, chapterId, dto, parts, actingUserId, isAdmin);
        if (added is not null)
        {
            logger.LogInformation("CourseContentAuthoringService::AddLessonAsync: added lesson {LessonId} with {PartCount} parts to course {CourseId} chapter {ChapterId} for user {ActingUserId}",
                added.LessonId, parts.Count, courseId, chapterId, actingUserId);
        }

        return added;
    }

    public Task<CourseDetailDto?> UpdateLessonDetailsAsync(int courseId, int chapterId, int lessonId, string title, bool includeInPreview, int actingUserId, bool isAdmin)
        => grpcCourseService.UpdateLessonAsync(courseId, chapterId, lessonId,
            new UpdateLessonDto { Title = title, Content = null, IncludeInPreview = includeInPreview }, actingUserId, isAdmin);

    public Task<CourseDetailDto?> ReplaceLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
        => grpcCourseService.ReplaceLessonPartsAsync(courseId, chapterId, lessonId, parts, actingUserId, isAdmin);

    public Task<CourseDetailDto?> AppendLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
        => grpcCourseService.AppendLessonPartsAsync(courseId, chapterId, lessonId, parts, actingUserId, isAdmin);
}

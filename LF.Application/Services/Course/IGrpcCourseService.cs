using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Enrollment;

namespace LF.Application.Services.Course;

public interface IGrpcCourseService
{
    Task<CourseDetailDto> CreateCourseAsync(CreateCourseDto dto, int createdByUserId);
    Task<CourseDetailDto> ImportCourseAsync(ImportCourseDto dto, int createdByUserId, CancellationToken cancellationToken = default);
    Task<EnrollmentSummaryDto?> EnrollUserAsync(int courseId, int targetUserId, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> GetCourseAsync(int id, int actingUserId, bool isAdmin);
    Task<PagedCoursesDto> ListCoursesAsync(int page, int pageSize, int actingUserId, bool isAdmin);
    Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync();
    Task<CategoryDto> CreateCategoryAsync(string name);
    Task<bool> DeleteCategoryAsync(int id);
    Task<CourseDetailDto?> AddChapterAsync(int courseId, string title, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> RenameChapterAsync(int courseId, int chapterId, string title, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> MoveChapterAsync(int courseId, int chapterId, MoveDirection direction, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> RemoveChapterAsync(int courseId, int chapterId, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> AddLessonAsync(int courseId, int chapterId, AddLessonDto dto, int actingUserId, bool isAdmin);
    Task<AddedLessonDto?> AddLessonWithPartsAsync(int courseId, int chapterId, AddLessonDto dto, IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);
    // A null dto.Content keeps the lesson's current content.
    Task<CourseDetailDto?> UpdateLessonAsync(int courseId, int chapterId, int lessonId, UpdateLessonDto dto, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> MoveLessonAsync(int courseId, int chapterId, int lessonId, MoveDirection direction, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> RemoveLessonAsync(int courseId, int chapterId, int lessonId, int actingUserId, bool isAdmin);
    Task<UpdateCourseDetailsResultDto?> UpdateCourseDetailsAsync(int courseId, UpdateCourseDetailsDto dto, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> PublishCourseAsync(int courseId, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> ReplaceLessonPartsAsync(int courseId, int chapterId, int lessonId, IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> AppendLessonPartsAsync(int courseId, int chapterId, int lessonId, IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);
    Task<UnpublishCourseResultDto?> UnpublishCourseAsync(int courseId, int actingUserId);
    Task<DeleteCourseResultDto?> DeleteCourseAsync(int courseId, int actingUserId, bool force);
    Task<PagedCourseEnrollmentsDto?> ListCourseEnrollmentsAsync(int courseId, int actingUserId, int page, int pageSize);
    Task<RemoveEnrollmentResultDto?> RemoveEnrollmentAsync(int courseId, int enrollmentId, int actingUserId);
}

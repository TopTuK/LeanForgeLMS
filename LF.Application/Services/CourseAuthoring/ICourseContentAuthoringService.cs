using LF.Application.ModelDto.Course;

namespace LF.Application.Services.CourseAuthoring;

// The content-editing slice of course authoring (chapters, lessons, lesson parts) used by LF.McpServer.
// Unlike ICourseAuthoringService it needs only the LF.CourseService gRPC client — no MinIO.
// Methods returning null mean the course, chapter or lesson was not found; a caller who is neither
// the owner nor an admin gets CourseAuthorizationException, invalid input ArgumentException.
public interface ICourseContentAuthoringService
{
    Task<PagedCoursesDto> ListCoursesAsync(int page, int pageSize, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> GetCourseAsync(int courseId, int actingUserId, bool isAdmin);
    Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync();
    Task<CourseDetailDto?> AddChapterAsync(int courseId, string title, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> RenameChapterAsync(int courseId, int chapterId, string title, int actingUserId, bool isAdmin);

    // Adds the lesson and its parts in one save, so rejected parts leave no lesson behind.
    Task<AddedLessonDto?> AddLessonAsync(int courseId, int chapterId, AddLessonDto dto,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);

    // Changes only the title and preview flag; the lesson's content is never sent, so a concurrent edit is kept.
    Task<CourseDetailDto?> UpdateLessonDetailsAsync(int courseId, int chapterId, int lessonId, string title, bool includeInPreview, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> ReplaceLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);

    // Adds the new parts after the lesson's current ones on the server, so two appends never overwrite each other.
    Task<CourseDetailDto?> AppendLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);
}

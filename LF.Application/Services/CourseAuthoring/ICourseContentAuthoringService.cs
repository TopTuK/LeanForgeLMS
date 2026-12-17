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

    // Adds the lesson, then writes its parts. These are two calls to LF.CourseService, so when the parts
    // are rejected the lesson already exists: LessonPartsRejectedException carries its id.
    Task<AddedLessonDto?> AddLessonAsync(int courseId, int chapterId, AddLessonDto dto,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);

    Task<CourseDetailDto?> UpdateLessonAsync(int courseId, int chapterId, int lessonId, UpdateLessonDto dto, int actingUserId, bool isAdmin);
    Task<CourseDetailDto?> ReplaceLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);

    // Keeps the lesson's current parts (including their uploaded media) and adds the new ones after them.
    Task<CourseDetailDto?> AppendLessonPartsAsync(int courseId, int chapterId, int lessonId,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin);
}

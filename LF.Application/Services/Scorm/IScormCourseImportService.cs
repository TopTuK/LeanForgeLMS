using LF.Application.ModelDto.Course;

namespace LF.Application.Services.Scorm;

public interface IScormCourseImportService
{
    Task<CourseDetailDto> ImportAsync(Stream package, int categoryId, int createdByUserId, CancellationToken cancellationToken = default);
}

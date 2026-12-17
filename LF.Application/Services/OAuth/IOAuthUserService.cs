using LF.Application.ModelDto.User;

namespace LF.Application.Services.OAuth;

public interface IOAuthUserService
{
    // The user, but only while they still hold a course-author role; null otherwise (or when deleted).
    Task<UserDto?> FindCourseAuthorAsync(int userId);
}

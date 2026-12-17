using LF.Application.Common.OAuth;
using LF.Application.ModelDto.User;
using LF.Application.Services.User;

namespace LF.Application.Services.OAuth;

internal sealed class OAuthUserService(IGrpcIdentityService grpcIdentityService) : IOAuthUserService
{
    public async Task<UserDto?> FindCourseAuthorAsync(int userId)
    {
        var user = await grpcIdentityService.GetUserProfileAsync(userId);
        return user is not null && CourseAuthorRoles.Contains(user.Role) ? user : null;
    }
}

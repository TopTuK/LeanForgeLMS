using Google.Protobuf.WellKnownTypes;
using LF.Application.ModelDto.Authentication;
using LF.Application.ModelDto.User;
using LF.IdentityService;
using LF.Infrastructure.Common.Mapping;
using Mapster;
using AppUserRole = LF.AppDomain.Models.User.Enums.UserRole;
using ProtoUserRole = LF.IdentityService.UserRole;

namespace LF.WebApiTests.Common.Mapping;

public class GrpcUserMappingConfigTests
{
    private static readonly DateTime CreatedAt = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private static TypeAdapterConfig CreateConfig()
    {
        var config = new TypeAdapterConfig();
        new GrpcUserMappingConfig().Register(config);
        return config;
    }

    [Fact]
    public void Adapt_GetUserReplyToUserDto_MapsFieldsAndConvertsRoleAndTimestamp()
    {
        var reply = new GetUserReply
        {
            Id = 7,
            Email = "ada@example.com",
            FirstName = "Ada",
            LastName = "Lovelace",
            Role = ProtoUserRole.Creator,
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
            AvatarKey = "avatars/7/a.png",
            Description = "Analytical engine",
            PreferredLanguage = "en",
        };

        var result = reply.Adapt<UserDto>(CreateConfig());

        Assert.Equal(7, result.Id);
        Assert.Equal("ada@example.com", result.Email);
        Assert.Equal("Ada", result.FirstName);
        Assert.Equal("Lovelace", result.LastName);
        Assert.Equal(AppUserRole.CourseCreator, result.Role);
        Assert.Equal(CreatedAt, result.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, result.CreatedAt.Kind);
        Assert.Equal("avatars/7/a.png", result.AvatarKey);
        Assert.Equal("Analytical engine", result.Description);
        Assert.Equal("en", result.PreferredLanguage);
    }

    [Fact]
    public void Adapt_GetUserReplyToUserDto_WithUnsetOptionalFields_MapsThemAsNull()
    {
        var reply = new GetUserReply
        {
            Id = 1,
            Email = "s@example.com",
            FirstName = "Sam",
            Role = ProtoUserRole.Student,
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
        };

        var result = reply.Adapt<UserDto>(CreateConfig());

        Assert.Equal(AppUserRole.Student, result.Role);
        Assert.Null(result.LastName);
        Assert.Null(result.AvatarKey);
        Assert.Null(result.Description);
        Assert.Null(result.PreferredLanguage);
    }

    [Fact]
    public void Adapt_UserAuthentificationDtoToGetUserRequest_ReplacesNullFirstNameWithEmptyString()
    {
        var dto = new UserAuthentificationDto { Sub = "sub", Email = "a@example.com", FirstName = null, LastName = "Lovelace" };

        var request = dto.Adapt<GetUserRequest>(CreateConfig());

        Assert.Equal("a@example.com", request.Email);
        Assert.Equal(string.Empty, request.FirstName);
        Assert.Equal("Lovelace", request.LastName);
    }

    [Fact]
    public void Adapt_EnsureUserWithRoleDtoToEnsureUserWithRoleRequest_MapsRoleByNumericValue()
    {
        var dto = new EnsureUserWithRoleDto { Email = "a@example.com", FirstName = null!, LastName = null, Role = AppUserRole.Admin };

        var request = dto.Adapt<EnsureUserWithRoleRequest>(CreateConfig());

        Assert.Equal("a@example.com", request.Email);
        Assert.Equal(string.Empty, request.FirstName);
        Assert.Null(request.LastName);
        Assert.Equal(ProtoUserRole.Admin, request.Role);
    }

    [Fact]
    public void Adapt_UpdateUserRoleDtoToUpdateUserRoleRequest_MapsRoleByNumericValue()
    {
        var dto = new UpdateUserRoleDto { Role = AppUserRole.CourseCreator };

        var request = dto.Adapt<UpdateUserRoleRequest>(CreateConfig());

        Assert.Equal(0, request.Id);
        Assert.Equal(ProtoUserRole.Creator, request.Role);
    }
}

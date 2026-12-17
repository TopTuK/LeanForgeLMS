using LF.AppDomain.Models.Course.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Application.Services.Course;
using LF.Application.Services.CourseAuthoring;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LF.ApplicationTests.Services.CourseAuthoring;

public class CourseContentAuthoringServiceTests
{
    private const int CourseId = 1;
    private const int ChapterId = 10;
    private const int LessonId = 31;
    private const int UserId = 5;

    private readonly Mock<IGrpcCourseService> _grpc = new();

    private CourseContentAuthoringService CreateService() =>
        new(NullLogger<CourseContentAuthoringService>.Instance, _grpc.Object);

    private static CourseDetailDto Course() => new() { Id = CourseId, Title = "Course" };

    private static ReplaceLessonPartInputDto TextInput(string html) => new() { PartType = LessonPartType.Text, Html = html };

    [Fact]
    public async Task AddLessonAsync_SendsTheLessonAndItsPartsInOneCall()
    {
        IReadOnlyList<ReplaceLessonPartInputDto> parts = [TextInput("<p>Hi</p>")];
        var added = new AddedLessonDto { LessonId = LessonId, Course = Course() };
        _grpc.Setup(s => s.AddLessonWithPartsAsync(CourseId, ChapterId, It.Is<AddLessonDto>(d => d.Title == "New"), parts, UserId, true))
            .ReturnsAsync(added);

        var result = await CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, parts, UserId, true);

        Assert.Same(added, result);
        _grpc.Verify(s => s.AddLessonAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<AddLessonDto>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
        _grpc.Verify(s => s.ReplaceLessonPartsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task AddLessonAsync_WhenCourseIsMissing_ReturnsNull()
    {
        _grpc.Setup(s => s.AddLessonWithPartsAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .ReturnsAsync((AddedLessonDto?)null);

        var result = await CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, [TextInput("x")], UserId, false);

        Assert.Null(result);
    }

    [Fact]
    public async Task AddLessonAsync_WhenNotTheOwner_LetsTheAuthorizationErrorThrough()
    {
        _grpc.Setup(s => s.AddLessonWithPartsAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .ThrowsAsync(new CourseAuthorizationException("not yours"));

        await Assert.ThrowsAsync<CourseAuthorizationException>(() =>
            CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, [], UserId, false));
    }

    [Fact]
    public async Task UpdateLessonDetailsAsync_NeverSendsContent()
    {
        _grpc.Setup(s => s.UpdateLessonAsync(CourseId, ChapterId, LessonId, It.IsAny<UpdateLessonDto>(), UserId, false)).ReturnsAsync(Course());

        await CreateService().UpdateLessonDetailsAsync(CourseId, ChapterId, LessonId, "Renamed", true, UserId, false);

        _grpc.Verify(s => s.UpdateLessonAsync(CourseId, ChapterId, LessonId,
            It.Is<UpdateLessonDto>(d => d.Title == "Renamed" && d.Content == null && d.IncludeInPreview), UserId, false));
    }

    [Fact]
    public async Task AppendLessonPartsAsync_SendsOnlyTheNewPartsToTheServerSideAppend()
    {
        IReadOnlyList<ReplaceLessonPartInputDto> parts = [TextInput("<p>Added</p>")];
        _grpc.Setup(s => s.AppendLessonPartsAsync(CourseId, ChapterId, LessonId, parts, UserId, false)).ReturnsAsync(Course());

        var result = await CreateService().AppendLessonPartsAsync(CourseId, ChapterId, LessonId, parts, UserId, false);

        Assert.NotNull(result);
        _grpc.Verify(s => s.GetCourseAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
        _grpc.Verify(s => s.ReplaceLessonPartsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
    }
}

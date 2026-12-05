using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Scorm;
using LF.Application.Services.Course;
using LF.Application.Services.Scorm;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LF.ApplicationTests.Services.Scorm;

public class ScormCourseImportServiceTests
{
    [Fact]
    public async Task ImportAsync_TruncatesTitlesAndKeepsDescription()
    {
        var longTitle = new string('A', 250);
        var longDescription = new string('B', 600);
        var lomDescription = "<p>" + longDescription + "</p>";
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Returns(new ScormCourseOutline
        {
            OrganizationTitle = longTitle,
            LomDescription = lomDescription,
            Chapters =
            [
                new ScormChapterOutline
                {
                    Title = new string('C', 250),
                    Lessons = [new ScormLessonOutline { Title = new string('D', 250), Html = "<p>Hi</p>" }],
                },
            ],
        });

        ImportCourseDto? captured = null;
        var grpc = new Mock<IGrpcCourseService>();
        grpc.Setup(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 7, It.IsAny<CancellationToken>()))
            .Callback<ImportCourseDto, int, CancellationToken>((dto, _, _) => captured = dto)
            .ReturnsAsync(new CourseDetailDto { Title = "ok", ShortIntroduction = "s", Description = "d", CategoryName = "c" });

        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object);

        await service.ImportAsync(Stream.Null, categoryId: 3, createdByUserId: 7, TestContext.Current.CancellationToken);

        Assert.NotNull(captured);
        Assert.Equal(3, captured.CategoryId);
        Assert.Equal(200, captured.Title.Length);
        Assert.StartsWith("A", captured.Title);
        Assert.Equal(500, captured.ShortIntroduction.Length);
        Assert.StartsWith("B", captured.ShortIntroduction);
        Assert.DoesNotContain("<p>", captured.ShortIntroduction);
        Assert.Equal(lomDescription, captured.Description);
        Assert.Equal(200, captured.Chapters[0].Title.Length);
        Assert.Equal(200, captured.Chapters[0].Lessons[0].Title.Length);
        Assert.Equal("<p>Hi</p>", captured.Chapters[0].Lessons[0].Html);
        grpc.Verify(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 7, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ImportAsync_WithoutDescription_UsesTitle()
    {
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Returns(new ScormCourseOutline
        {
            LomTitle = "From LOM",
            Chapters = [new ScormChapterOutline { Title = "Chapter", Lessons = [new ScormLessonOutline { Title = "Lesson" }] }],
        });

        ImportCourseDto? captured = null;
        var grpc = new Mock<IGrpcCourseService>();
        grpc.Setup(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 1, It.IsAny<CancellationToken>()))
            .Callback<ImportCourseDto, int, CancellationToken>((dto, _, _) => captured = dto)
            .ReturnsAsync(new CourseDetailDto { Title = "ok", ShortIntroduction = "s", Description = "d", CategoryName = "c" });

        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object);

        await service.ImportAsync(Stream.Null, categoryId: 2, createdByUserId: 1, TestContext.Current.CancellationToken);

        Assert.NotNull(captured);
        Assert.Equal("From LOM", captured.Title);
        Assert.Equal("From LOM", captured.ShortIntroduction);
        Assert.Equal("From LOM", captured.Description);
    }

    [Fact]
    public async Task ImportAsync_InvalidPackage_PropagatesAndDoesNotCallCourseService()
    {
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Throws(new InvalidScormPackageException("not a package"));
        var grpc = new Mock<IGrpcCourseService>();
        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object);

        await Assert.ThrowsAsync<InvalidScormPackageException>(() => service.ImportAsync(Stream.Null, categoryId: 1, createdByUserId: 1, TestContext.Current.CancellationToken));

        grpc.Verify(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

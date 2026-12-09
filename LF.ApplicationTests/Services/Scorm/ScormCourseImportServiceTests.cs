using LF.AppDomain.Models.Course.Enums;
using LF.Application.Common.Interfaces;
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
    public async Task ImportAsync_KeepsCallerDetailsAndTruncatesChapterTitles()
    {
        var longTitle = new string('A', 250);
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Returns(new ScormPackageReadResult
        {
            OrganizationTitle = longTitle,
            LomTitle = "From package",
            LomDescription = "<p>" + new string('B', 600) + "</p>",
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
        var storage = new Mock<IFileStorageService>();
        grpc.Setup(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 7, It.IsAny<CancellationToken>()))
            .Callback<ImportCourseDto, int, CancellationToken>((dto, _, _) => captured = dto)
            .ReturnsAsync(new CourseDetailDto { Title = "ok", ShortIntroduction = "s", Description = "d", CategoryName = "c" });

        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object, storage.Object);
        var details = CallerDetails(categoryId: 3);

        await service.ImportAsync(Stream.Null, details, createdByUserId: 7, TestContext.Current.CancellationToken);

        Assert.NotNull(captured);
        Assert.Equal(details.CategoryId, captured.CategoryId);
        Assert.Equal(details.Title, captured.Title);
        Assert.Equal(details.ShortIntroduction, captured.ShortIntroduction);
        Assert.Equal(details.Description, captured.Description);
        Assert.Equal(details.PricingType, captured.PricingType);
        Assert.Equal(details.Price, captured.Price);
        Assert.Equal(details.EnrollmentMode, captured.EnrollmentMode);
        Assert.Equal(details.CoverType, captured.CoverType);
        Assert.Equal(details.CoverColor, captured.CoverColor);
        Assert.Equal(200, captured.Chapters[0].Title.Length);
        Assert.StartsWith("C", captured.Chapters[0].Title);
        Assert.Equal(200, captured.Chapters[0].Lessons[0].Title.Length);
        Assert.Equal("<p>Hi</p>", captured.Chapters[0].Lessons[0].Html);
        grpc.Verify(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 7, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ImportAsync_TruncatesTitlesWithoutSplitingASurrogatePair()
    {
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Returns(new ScormPackageReadResult
        {
            Chapters =
            [
                new ScormChapterOutline
                {
                    Title = "Chapter",
                    // 199 units + a surrogate pair: the 200-unit cut would land inside the emoji.
                    Lessons =
                    [
                        new ScormLessonOutline { Title = new string('D', 199) + "\U0001F600", Html = "<p>Split</p>" },
                        // 198 units + a complete surrogate pair: the cut lands cleanly after it.
                        new ScormLessonOutline { Title = new string('E', 198) + "\U0001F600" + "x", Html = "<p>Whole</p>" },
                    ],
                },
            ],
        });

        ImportCourseDto? captured = null;
        var grpc = new Mock<IGrpcCourseService>();
        var storage = new Mock<IFileStorageService>();
        grpc.Setup(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 1, It.IsAny<CancellationToken>()))
            .Callback<ImportCourseDto, int, CancellationToken>((dto, _, _) => captured = dto)
            .ReturnsAsync(new CourseDetailDto { Title = "ok", ShortIntroduction = "s", Description = "d", CategoryName = "c" });

        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object, storage.Object);

        await service.ImportAsync(Stream.Null, CallerDetails(categoryId: 1), createdByUserId: 1, TestContext.Current.CancellationToken);

        Assert.NotNull(captured);
        var splitCut = captured.Chapters[0].Lessons[0].Title;
        Assert.Equal(new string('D', 199), splitCut);
        var wholeCut = captured.Chapters[0].Lessons[1].Title;
        Assert.Equal(200, wholeCut.Length);
        Assert.Equal(new string('E', 198) + "\U0001F600", wholeCut);
    }

    [Fact]
    public async Task ImportAsync_IgnoresPackageTitleAndDescription()
    {
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Returns(new ScormPackageReadResult
        {
            LomTitle = "From LOM",
            LomDescription = "Package description",
            Chapters = [new ScormChapterOutline { Title = "Chapter", Lessons = [new ScormLessonOutline { Title = "Lesson" }] }],
        });

        ImportCourseDto? captured = null;
        var grpc = new Mock<IGrpcCourseService>();
        var storage = new Mock<IFileStorageService>();
        grpc.Setup(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 1, It.IsAny<CancellationToken>()))
            .Callback<ImportCourseDto, int, CancellationToken>((dto, _, _) => captured = dto)
            .ReturnsAsync(new CourseDetailDto { Title = "ok", ShortIntroduction = "s", Description = "d", CategoryName = "c" });

        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object, storage.Object);
        var details = CallerDetails(categoryId: 2);

        await service.ImportAsync(Stream.Null, details, createdByUserId: 1, TestContext.Current.CancellationToken);

        Assert.NotNull(captured);
        Assert.Equal(details.Title, captured.Title);
        Assert.Equal(details.ShortIntroduction, captured.ShortIntroduction);
        Assert.Equal(details.Description, captured.Description);
        Assert.Equal("Chapter", captured.Chapters[0].Title);
        Assert.Equal("Lesson", captured.Chapters[0].Lessons[0].Title);
    }

    [Fact]
    public async Task ImportAsync_InvalidPackage_PropagatesAndDoesNotCallCourseService()
    {
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Throws(new InvalidScormPackageException("not a package"));
        var grpc = new Mock<IGrpcCourseService>();
        var storage = new Mock<IFileStorageService>();
        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object, storage.Object);

        await Assert.ThrowsAsync<InvalidScormPackageException>(() =>
            service.ImportAsync(Stream.Null, CallerDetails(categoryId: 1), createdByUserId: 1, TestContext.Current.CancellationToken));

        grpc.Verify(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportAsync_LaunchPackage_UploadsZipAndSendsScormMetadata()
    {
        var reader = new Mock<IScormPackageReader>();
        reader.Setup(r => r.Read(It.IsAny<Stream>())).Returns(new ScormPackageReadResult
        {
            Kind = ScormPackageKind.Launch,
            LomTitle = "Kanban",
            LaunchTitle = "Player",
            LaunchPath = "index.html",
            Chapters = [new ScormChapterOutline { Title = "Chapter", Lessons = [new ScormLessonOutline { Title = "Lesson" }] }],
        });

        ImportCourseDto? captured = null;
        var grpc = new Mock<IGrpcCourseService>();
        grpc.Setup(g => g.ImportCourseAsync(It.IsAny<ImportCourseDto>(), 1, It.IsAny<CancellationToken>()))
            .Callback<ImportCourseDto, int, CancellationToken>((dto, _, _) => captured = dto)
            .ReturnsAsync(new CourseDetailDto { Title = "ok", ShortIntroduction = "s", Description = "d", CategoryName = "c" });

        var storage = new Mock<IFileStorageService>();
        var service = new ScormCourseImportService(NullLogger<ScormCourseImportService>.Instance, reader.Object, grpc.Object, storage.Object);

        await service.ImportAsync(new MemoryStream([1, 2, 3]), CallerDetails(categoryId: 1), createdByUserId: 1, TestContext.Current.CancellationToken);

        storage.Verify(s => s.UploadAsync(
            It.Is<string>(key => key.StartsWith("scorm-packages/", StringComparison.Ordinal) && key.EndsWith(".zip", StringComparison.Ordinal)),
            It.IsAny<Stream>(),
            "application/zip",
            It.IsAny<CancellationToken>()), Times.Once);

        Assert.NotNull(captured);
        Assert.NotNull(captured.ScormPackage);
        Assert.Equal("index.html", captured.ScormPackage!.LaunchPath);
        Assert.Equal("Kanban", captured.ScormPackage.ManifestTitle);
    }

    private static CreateCourseDto CallerDetails(int categoryId) => new()
    {
        Title = "Caller title",
        ShortIntroduction = "Caller short",
        Description = "Caller description",
        CategoryId = categoryId,
        PricingType = CoursePricingType.Paid,
        Price = 1500m,
        EnrollmentMode = CourseEnrollmentMode.Managed,
        CoverType = CourseCoverType.Color,
        CoverColor = CourseCoverColor.Ocean,
    };
}

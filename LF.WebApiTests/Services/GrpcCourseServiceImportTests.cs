using Grpc.Core;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Infrastructure.Services.Course;
using LF.CourseService;
using Microsoft.Extensions.Logging.Abstractions;
using AppCourseCoverColor = LF.AppDomain.Models.Course.Enums.CourseCoverColor;
using AppCourseCoverType = LF.AppDomain.Models.Course.Enums.CourseCoverType;

namespace LF.WebApiTests.Services;

public class GrpcCourseServiceImportTests
{
    // The generated client's virtual methods return AsyncUnaryCall<T>, so a subclass stands in for
    // the channel by overriding one and throwing, exactly as a failed call would surface.
    private sealed class FailingImportClient(StatusCode status) : CourseServiceRpc.CourseServiceRpcClient
    {
        public override AsyncUnaryCall<CourseDetailReply> ImportCourseAsync(
            ImportCourseRequest request,
            Metadata headers,
            DateTime? deadline,
            CancellationToken cancellationToken)
            => throw new RpcException(new Status(status, "SCORM lesson HTML is too large."));
    }

    private static ImportCourseDto ImportDto() => new()
    {
        CategoryId = 1,
        Title = "Imported",
        ShortIntroduction = "Short",
        Description = "Description",
        CoverType = AppCourseCoverType.Color,
        CoverColor = AppCourseCoverColor.Ocean,
        Chapters =
        [
            new ImportChapterDto { Title = "Start", Lessons = [new ImportLessonDto { Title = "Welcome", Html = "<p>Hello</p>" }] },
        ],
    };

    private static GrpcCourseService CreateService(StatusCode status)
        => new(NullLogger<GrpcCourseService>.Instance, new FailingImportClient(status));

    [Fact]
    public async Task ImportCourseAsync_ServerRejectsOversizedSanitizedContent_ReportsInvalidPackage()
    {
        var service = CreateService(StatusCode.ResourceExhausted);

        var ex = await Assert.ThrowsAsync<InvalidScormPackageException>(() =>
            service.ImportCourseAsync(ImportDto(), createdByUserId: 1, TestContext.Current.CancellationToken));

        Assert.Contains("too large", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ImportCourseAsync_ServerRejectsAnArgument_ReportsArgumentException()
    {
        var service = CreateService(StatusCode.InvalidArgument);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ImportCourseAsync(ImportDto(), createdByUserId: 1, TestContext.Current.CancellationToken));
    }
}

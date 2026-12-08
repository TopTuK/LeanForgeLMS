using LF.Application.ModelDto.Course;
using LF.Application.Services.Course;
using Microsoft.Extensions.Logging;

namespace LF.Application.Services.Scorm;

internal sealed class ScormCourseImportService(
    ILogger<ScormCourseImportService> logger,
    IScormPackageReader packageReader,
    IGrpcCourseService grpcCourseService) : IScormCourseImportService
{
    private readonly ILogger<ScormCourseImportService> _logger = logger;
    private readonly IScormPackageReader _packageReader = packageReader;
    private readonly IGrpcCourseService _grpcCourseService = grpcCourseService;

    public async Task<CourseDetailDto> ImportAsync(Stream package, CreateCourseDto details, int createdByUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(details);

        _logger.LogInformation("ScormCourseImportService::ImportAsync: called with Title={Title} CategoryId={CategoryId} CreatedByUserId={CreatedByUserId}",
            details.Title, details.CategoryId, createdByUserId);

        var outline = _packageReader.Read(package);
        var dto = new ImportCourseDto
        {
            CategoryId = details.CategoryId,
            Title = details.Title,
            ShortIntroduction = details.ShortIntroduction,
            Description = details.Description,
            PricingType = details.PricingType,
            Price = details.Price,
            EnrollmentMode = details.EnrollmentMode,
            CoverType = details.CoverType,
            CoverColor = details.CoverColor,
            CoverImageStorageObjectId = details.CoverImageStorageObjectId,
            Chapters = ScormCourseOutlineMapper.ToChapters(outline),
        };
        return await _grpcCourseService.ImportCourseAsync(dto, createdByUserId, cancellationToken);
    }
}

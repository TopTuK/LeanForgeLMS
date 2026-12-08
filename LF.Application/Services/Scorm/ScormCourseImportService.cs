using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Scorm;
using LF.Application.Common.Interfaces;
using LF.Application.Services.Course;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LF.Application.Services.Scorm;

internal sealed class ScormCourseImportService(
    ILogger<ScormCourseImportService> logger,
    IScormPackageReader packageReader,
    IGrpcCourseService grpcCourseService,
    [FromKeyedServices("storage")] IFileStorageService fileStorageService) : IScormCourseImportService
{
    private readonly ILogger<ScormCourseImportService> _logger = logger;
    private readonly IScormPackageReader _packageReader = packageReader;
    private readonly IGrpcCourseService _grpcCourseService = grpcCourseService;
    private readonly IFileStorageService _fileStorageService = fileStorageService;

    public async Task<CourseDetailDto> ImportAsync(Stream package, CreateCourseDto details, int createdByUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(details);

        _logger.LogInformation("ScormCourseImportService::ImportAsync: called with Title={Title} CategoryId={CategoryId} CreatedByUserId={CreatedByUserId}",
            details.Title, details.CategoryId, createdByUserId);

        await using var bufferedPackage = await BufferPackageAsync(package, cancellationToken);
        var outline = _packageReader.Read(bufferedPackage);
        bufferedPackage.Position = 0;

        ScormPackageImportDto? scormPackage = null;
        if (outline.Kind == ScormPackageKind.Launch)
        {
            var objectKey = $"scorm-packages/{Guid.NewGuid():N}.zip";
            await _fileStorageService.UploadAsync(objectKey, bufferedPackage, "application/zip", cancellationToken);
            scormPackage = new ScormPackageImportDto
            {
                ObjectKey = objectKey,
                LaunchPath = outline.LaunchPath ?? throw new InvalidOperationException("SCORM launch packages must have a launch path."),
                ManifestTitle = outline.LomTitle ?? outline.OrganizationTitle ?? outline.LaunchTitle,
            };
        }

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
            ScormPackage = scormPackage,
            Chapters = ScormCourseOutlineMapper.ToChapters(outline),
        };
        return await _grpcCourseService.ImportCourseAsync(dto, createdByUserId, cancellationToken);
    }

    private static async Task<MemoryStream> BufferPackageAsync(Stream package, CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();
        await package.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        return buffer;
    }
}

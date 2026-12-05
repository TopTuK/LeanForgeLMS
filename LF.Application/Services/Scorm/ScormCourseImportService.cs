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

    public async Task<CourseDetailDto> ImportAsync(Stream package, int categoryId, int createdByUserId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("ScormCourseImportService::ImportAsync: called with CategoryId={CategoryId} CreatedByUserId={CreatedByUserId}",
            categoryId, createdByUserId);

        var outline = _packageReader.Read(package);
        var dto = ScormCourseOutlineMapper.ToImportDto(outline, categoryId);
        return await _grpcCourseService.ImportCourseAsync(dto, createdByUserId, cancellationToken);
    }
}

using LF.AppDomain.Models.Course.Enums;

namespace LF.Application.ModelDto.Course;

public sealed class ImportCourseDto
{
    public int CategoryId { get; init; }
    public string Title { get; init; } = null!;
    public string ShortIntroduction { get; init; } = null!;
    public string Description { get; init; } = null!;
    public CoursePricingType PricingType { get; init; } = CoursePricingType.Free;
    public decimal? Price { get; init; }
    public CourseEnrollmentMode EnrollmentMode { get; init; } = CourseEnrollmentMode.Open;
    public CourseCoverType CoverType { get; init; } = CourseCoverType.None;
    public CourseCoverColor? CoverColor { get; init; }
    public int? CoverImageStorageObjectId { get; init; }
    public ScormPackageImportDto? ScormPackage { get; init; }
    public IReadOnlyList<ImportChapterDto> Chapters { get; init; } = [];
}

public sealed class ScormPackageImportDto
{
    public string ObjectKey { get; init; } = null!;
    public string LaunchPath { get; init; } = null!;
    public string? ManifestTitle { get; init; }
}

public sealed class ImportChapterDto
{
    public string Title { get; init; } = null!;
    public IReadOnlyList<ImportLessonDto> Lessons { get; init; } = [];
}

public sealed class ImportLessonDto
{
    public string Title { get; init; } = null!;
    public string? Html { get; init; }
}

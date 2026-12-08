using LF.AppDomain.Models.Course.Enums;

namespace LF.Application.ModelDto.Enrollment;

public sealed class EnrollmentDetailDto
{
    public int Id { get; init; }
    public int CourseId { get; init; }
    public string CourseTitle { get; init; } = null!;
    public string CourseDescription { get; init; } = null!;
    public EnrollmentStatus Status { get; init; }
    public decimal PricePaid { get; init; }
    public DateTime EnrolledAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public IReadOnlyList<EnrollmentChapterDto> Chapters { get; init; } = [];
    public bool IsScormCourse { get; init; }
    public string? ScormPackageObjectKey { get; init; }
    public string? ScormLaunchPath { get; init; }
    public string? ScormManifestTitle { get; init; }

    // Set when an admin has unpublished the course; Chapters is then empty for a student.
    // Phrased negatively so every DTO built without it defaults to "available".
    public bool IsCourseUnavailable { get; init; }
}

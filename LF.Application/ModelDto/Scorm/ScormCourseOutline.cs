namespace LF.Application.ModelDto.Scorm;

public enum ScormPackageKind
{
    NativeImport = 0,
    Launch = 1,
}

public sealed class ScormPackageReadResult
{
    public ScormPackageKind Kind { get; init; } = ScormPackageKind.NativeImport;
    public string? OrganizationTitle { get; init; }
    public string? LomTitle { get; init; }
    public string? LomDescription { get; init; }
    public string? LaunchPath { get; init; }
    public string? LaunchTitle { get; init; }
    public IReadOnlyList<ScormChapterOutline> Chapters { get; init; } = [];
}

public sealed class ScormCourseOutline
{
    public string? OrganizationTitle { get; init; }
    public string? LomTitle { get; init; }
    public string? LomDescription { get; init; }
    public IReadOnlyList<ScormChapterOutline> Chapters { get; init; } = [];
}

public sealed class ScormChapterOutline
{
    public string Title { get; init; } = "";
    public IReadOnlyList<ScormLessonOutline> Lessons { get; init; } = [];
}

public sealed class ScormLessonOutline
{
    public string Title { get; init; } = "";
    public string? Html { get; init; }
}

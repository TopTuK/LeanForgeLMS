namespace LF.Application.ModelDto.Scorm;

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

namespace LF.Application.ModelDto.Course;

public sealed class ImportCourseDto
{
    public int CategoryId { get; init; }
    public string Title { get; init; } = null!;
    public string ShortIntroduction { get; init; } = null!;
    public string Description { get; init; } = null!;
    public IReadOnlyList<ImportChapterDto> Chapters { get; init; } = [];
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

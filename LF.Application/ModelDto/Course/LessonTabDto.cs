namespace LF.Application.ModelDto.Course;

public sealed class LessonTabDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public int SortOrder { get; init; }
}

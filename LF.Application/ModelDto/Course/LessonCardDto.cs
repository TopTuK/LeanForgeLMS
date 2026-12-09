namespace LF.Application.ModelDto.Course;

public sealed class LessonCardDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int SortOrder { get; init; }
}

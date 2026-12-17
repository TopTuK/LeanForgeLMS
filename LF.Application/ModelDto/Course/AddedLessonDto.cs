namespace LF.Application.ModelDto.Course;

public sealed class AddedLessonDto
{
    public int LessonId { get; init; }
    public CourseDetailDto Course { get; init; } = null!;
}

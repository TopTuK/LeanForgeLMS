namespace LF.Application.Common.Exceptions;

// The lesson was created but its parts were rejected; the lesson exists (empty) and can be fixed by
// replacing its parts.
public sealed class LessonPartsRejectedException(int lessonId, string message, Exception innerException)
    : Exception(message, innerException)
{
    public int LessonId { get; } = lessonId;
}

using LF.AppDomain.Models.Course.Enums;

namespace LF.Application.ModelDto.Course;

public sealed class ReplaceLessonPartInputDto
{
    public LessonPartType PartType { get; init; }
    public string? Html { get; init; }
    public int? StorageObjectId { get; init; }
    public IReadOnlyList<QuizQuestionInputDto>? QuizQuestions { get; init; }
    public int? QuizPassThresholdPercent { get; init; }
    public IReadOnlyList<LessonPartFileInputDto>? Files { get; init; }
    public IReadOnlyList<LessonCardInputDto>? Cards { get; init; }
    public IReadOnlyList<LessonTabInputDto>? Tabs { get; init; }
}

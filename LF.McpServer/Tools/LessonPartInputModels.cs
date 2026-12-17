using System.ComponentModel;
using LF.AppDomain.Models.Course.Enums;
using LF.Application.ModelDto.Course;
using ModelContextProtocol;

namespace LF.McpServer.Tools;

[Description("One block of lesson content. Set only the fields that belong to its type; call get_lesson_part_schema for the rules.")]
public sealed record McpLessonPart(
    [property: Description("Text, Image, Video, Audio, Quiz, Files, Cards or Tabs.")] string Type,
    [property: Description("Text parts: the content as HTML (p, h1-h3, ul/ol/li, strong, em, a, blockquote, pre/code, table...). Sanitized on save.")] string? Html = null,
    [property: Description("Video, Audio and legacy single-image parts: id of an already uploaded storage object (see get_course).")] int? StorageObjectId = null,
    [property: Description("Quiz parts: the questions, in order.")] IReadOnlyList<McpQuizQuestion>? QuizQuestions = null,
    [property: Description("Quiz parts: percent of correct answers needed to pass, 1-100 (default 60).")] int? QuizPassThresholdPercent = null,
    [property: Description("Image and Files parts: already uploaded files (see get_course), in order.")] IReadOnlyList<McpLessonFile>? Files = null,
    [property: Description("Cards parts: the cards, in order.")] IReadOnlyList<McpLessonCard>? Cards = null,
    [property: Description("Tabs parts: the tabs, in order.")] IReadOnlyList<McpLessonTab>? Tabs = null);

public sealed record McpQuizQuestion(
    [property: Description("The question text.")] string Text,
    [property: Description("SingleChoice (exactly one correct option) or MultipleChoice (one or more).")] string QuestionType,
    [property: Description("At least two options, in order.")] IReadOnlyList<McpQuizOption> Options);

public sealed record McpQuizOption(
    [property: Description("The option text.")] string Text,
    [property: Description("Whether this option is a correct answer.")] bool IsCorrect);

public sealed record McpLessonFile(
    [property: Description("File name shown to students.")] string FileName,
    [property: Description("Id of the uploaded storage object.")] int StorageObjectId);

public sealed record McpLessonCard(
    [property: Description("Card title (plain text).")] string Title,
    [property: Description("Card description (plain text).")] string Description);

public sealed record McpLessonTab(
    [property: Description("Tab title (plain text).")] string Title,
    [property: Description("Tab body (plain text).")] string Text);

internal static class LessonPartInputMapper
{
    public static IReadOnlyList<ReplaceLessonPartInputDto> ToDtos(IReadOnlyList<McpLessonPart>? parts) =>
        parts is null ? [] : [.. parts.Select((part, index) => ToDto(part, index + 1))];

    // Only the enum names are checked here; the domain entities enforce everything else and their
    // messages are returned to the client as tool errors.
    private static ReplaceLessonPartInputDto ToDto(McpLessonPart part, int position)
    {
        if (!Enum.TryParse<LessonPartType>(part.Type, ignoreCase: true, out var partType) || !Enum.IsDefined(partType))
            throw new McpException($"Part {position}: unknown type '{part.Type}'. Use one of: {string.Join(", ", Enum.GetNames<LessonPartType>())}.");

        return new ReplaceLessonPartInputDto
        {
            PartType = partType,
            Html = part.Html,
            StorageObjectId = part.StorageObjectId,
            QuizQuestions = part.QuizQuestions is null ? null :
                [.. part.QuizQuestions.Select((question, questionIndex) => new QuizQuestionInputDto
                {
                    Text = question.Text,
                    QuestionType = ParseQuestionType(question.QuestionType, position, questionIndex + 1),
                    SortOrder = questionIndex + 1,
                    Options = [.. (question.Options ?? []).Select((option, optionIndex) => new QuizOptionInputDto
                    {
                        Text = option.Text,
                        IsCorrect = option.IsCorrect,
                        SortOrder = optionIndex + 1,
                    })],
                })],
            QuizPassThresholdPercent = part.QuizPassThresholdPercent,
            Files = part.Files is null ? null :
                [.. part.Files.Select(file => new LessonPartFileInputDto { FileName = file.FileName, StorageObjectId = file.StorageObjectId })],
            Cards = part.Cards is null ? null :
                [.. part.Cards.Select(card => new LessonCardInputDto { Title = card.Title, Description = card.Description })],
            Tabs = part.Tabs is null ? null :
                [.. part.Tabs.Select(tab => new LessonTabInputDto { Title = tab.Title, Text = tab.Text })],
        };
    }

    private static QuestionType ParseQuestionType(string? value, int partPosition, int questionPosition)
    {
        if (Enum.TryParse<QuestionType>(value, ignoreCase: true, out var questionType) && Enum.IsDefined(questionType))
            return questionType;

        throw new McpException($"Part {partPosition}, question {questionPosition}: unknown question type '{value}'. Use SingleChoice or MultipleChoice.");
    }
}

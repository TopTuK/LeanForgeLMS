using LF.AppDomain.Models.Course.Enums;
using LF.McpServer.Tools;
using ModelContextProtocol;

namespace LF.McpServerTests.Tools;

public class LessonPartInputMapperTests
{
    [Fact]
    public void ToDtos_Null_ReturnsEmpty()
    {
        Assert.Empty(LessonPartInputMapper.ToDtos(null));
    }

    [Theory]
    [InlineData("Text", LessonPartType.Text)]
    [InlineData("text", LessonPartType.Text)]
    [InlineData("IMAGE", LessonPartType.Image)]
    [InlineData("Video", LessonPartType.Video)]
    [InlineData("Audio", LessonPartType.Audio)]
    [InlineData("Quiz", LessonPartType.Quiz)]
    [InlineData("Files", LessonPartType.Files)]
    [InlineData("Cards", LessonPartType.Cards)]
    [InlineData("Tabs", LessonPartType.Tabs)]
    public void ToDtos_ParsesEveryPartTypeIgnoringCase(string type, LessonPartType expected)
    {
        var dto = Assert.Single(LessonPartInputMapper.ToDtos([new McpLessonPart(type)]));

        Assert.Equal(expected, dto.PartType);
    }

    [Theory]
    [InlineData("Paragraph")]
    [InlineData("")]
    [InlineData("42")]
    public void ToDtos_UnknownPartType_ThrowsToolErrorNamingThePart(string type)
    {
        var ex = Assert.Throws<McpException>(() =>
            LessonPartInputMapper.ToDtos([new McpLessonPart("Text", Html: "<p>x</p>"), new McpLessonPart(type)]));

        Assert.StartsWith("Part 2:", ex.Message);
        Assert.Contains("Text, Image, Video, Audio, Quiz, Files, Cards, Tabs", ex.Message);
    }

    [Fact]
    public void ToDtos_Text_KeepsHtml()
    {
        var dto = Assert.Single(LessonPartInputMapper.ToDtos([new McpLessonPart("Text", Html: "<p>Hello</p>")]));

        Assert.Equal("<p>Hello</p>", dto.Html);
        Assert.Null(dto.QuizQuestions);
        Assert.Null(dto.Files);
    }

    [Fact]
    public void ToDtos_Quiz_NumbersQuestionsAndOptionsInOrder()
    {
        var part = new McpLessonPart("Quiz",
            QuizPassThresholdPercent: 75,
            QuizQuestions:
            [
                new McpQuizQuestion("Q1", "singlechoice", [new McpQuizOption("A", true), new McpQuizOption("B", false)]),
                new McpQuizQuestion("Q2", "MultipleChoice", [new McpQuizOption("C", true), new McpQuizOption("D", true)]),
            ]);

        var dto = Assert.Single(LessonPartInputMapper.ToDtos([part]));

        Assert.Equal(75, dto.QuizPassThresholdPercent);
        Assert.Collection(dto.QuizQuestions!,
            q =>
            {
                Assert.Equal(("Q1", QuestionType.SingleChoice, 1), (q.Text, q.QuestionType, q.SortOrder));
                Assert.Equal([("A", true, 1), ("B", false, 2)], q.Options.Select(o => (o.Text, o.IsCorrect, o.SortOrder)));
            },
            q => Assert.Equal(("Q2", QuestionType.MultipleChoice, 2), (q.Text, q.QuestionType, q.SortOrder)));
    }

    [Fact]
    public void ToDtos_Quiz_UnknownQuestionType_ThrowsToolError()
    {
        var part = new McpLessonPart("Quiz", QuizQuestions: [new McpQuizQuestion("Q", "TrueFalse", [])]);

        var ex = Assert.Throws<McpException>(() => LessonPartInputMapper.ToDtos([part]));

        Assert.Contains("Part 1, question 1", ex.Message);
    }

    [Fact]
    public void ToDtos_MediaFilesCardsAndTabs_AreMapped()
    {
        IReadOnlyList<McpLessonPart> parts =
        [
            new McpLessonPart("Video", StorageObjectId: 7),
            new McpLessonPart("Image", Files: [new McpLessonFile("a.png", 11), new McpLessonFile("b.png", 12)]),
            new McpLessonPart("Cards", Cards: [new McpLessonCard("Title", "Description")]),
            new McpLessonPart("Tabs", Tabs: [new McpLessonTab("One", "1"), new McpLessonTab("Two", "2")]),
        ];

        var dtos = LessonPartInputMapper.ToDtos(parts);

        Assert.Equal(7, dtos[0].StorageObjectId);
        Assert.Equal([("a.png", 11), ("b.png", 12)], dtos[1].Files!.Select(f => (f.FileName, f.StorageObjectId)));
        Assert.Equal(("Title", "Description"), (dtos[2].Cards![0].Title, dtos[2].Cards![0].Description));
        Assert.Equal(["One", "Two"], dtos[3].Tabs!.Select(t => t.Title));
    }
}

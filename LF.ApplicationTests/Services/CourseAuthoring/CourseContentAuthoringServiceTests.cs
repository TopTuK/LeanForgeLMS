using LF.AppDomain.Models.Course.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Application.Services.Course;
using LF.Application.Services.CourseAuthoring;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LF.ApplicationTests.Services.CourseAuthoring;

public class CourseContentAuthoringServiceTests
{
    private const int CourseId = 1;
    private const int ChapterId = 10;
    private const int UserId = 5;

    private readonly Mock<IGrpcCourseService> _grpc = new();

    private CourseContentAuthoringService CreateService() =>
        new(NullLogger<CourseContentAuthoringService>.Instance, _grpc.Object);

    private static CourseDetailDto Course(params LessonDto[] lessons) => new()
    {
        Id = CourseId,
        Title = "Course",
        Chapters =
        [
            new ChapterDto { Id = 99, Title = "Other", SortOrder = 2, Lessons = [new LessonDto { Id = 500, Title = "Elsewhere", SortOrder = 9 }] },
            new ChapterDto { Id = ChapterId, Title = "Chapter", SortOrder = 1, Lessons = lessons },
        ],
    };

    private static ReplaceLessonPartInputDto TextInput(string html) => new() { PartType = LessonPartType.Text, Html = html };

    [Fact]
    public async Task AddLessonAsync_ReturnsTheChaptersLastLesson()
    {
        var course = Course(
            new LessonDto { Id = 31, Title = "Newest", SortOrder = 3 },
            new LessonDto { Id = 30, Title = "Older", SortOrder = 1 });
        _grpc.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), UserId, false)).ReturnsAsync(course);

        var result = await CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "Newest" }, [], UserId, false);

        Assert.NotNull(result);
        Assert.Equal(31, result.LessonId);
        Assert.Same(course, result.Course);
        _grpc.Verify(s => s.ReplaceLessonPartsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task AddLessonAsync_WithParts_WritesThemToTheNewLesson()
    {
        IReadOnlyList<ReplaceLessonPartInputDto> parts = [TextInput("<p>Hi</p>")];
        var withParts = Course(new LessonDto { Id = 31, Title = "New", SortOrder = 1 });
        _grpc.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), UserId, true))
            .ReturnsAsync(Course(new LessonDto { Id = 31, Title = "New", SortOrder = 1 }));
        _grpc.Setup(s => s.ReplaceLessonPartsAsync(CourseId, ChapterId, 31, parts, UserId, true)).ReturnsAsync(withParts);

        var result = await CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, parts, UserId, true);

        Assert.NotNull(result);
        Assert.Same(withParts, result.Course);
    }

    [Fact]
    public async Task AddLessonAsync_WhenCourseIsMissing_ReturnsNull()
    {
        _grpc.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), UserId, false)).ReturnsAsync((CourseDetailDto?)null);

        var result = await CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, [TextInput("x")], UserId, false);

        Assert.Null(result);
    }

    [Theory]
    [InlineData(typeof(ArgumentException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task AddLessonAsync_WhenPartsAreRejected_ThrowsWithTheCreatedLessonId(Type exceptionType)
    {
        var rejection = (Exception)Activator.CreateInstance(exceptionType, "Quiz questions require at least two options.")!;
        _grpc.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), UserId, false))
            .ReturnsAsync(Course(new LessonDto { Id = 31, Title = "New", SortOrder = 1 }));
        _grpc.Setup(s => s.ReplaceLessonPartsAsync(CourseId, ChapterId, 31, It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .ThrowsAsync(rejection);

        var ex = await Assert.ThrowsAsync<LessonPartsRejectedException>(() =>
            CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, [TextInput("x")], UserId, false));

        Assert.Equal(31, ex.LessonId);
        Assert.Equal(rejection.Message, ex.Message);
        Assert.Same(rejection, ex.InnerException);
    }

    [Fact]
    public async Task AddLessonAsync_WhenNotTheOwner_LetsTheAuthorizationErrorThrough()
    {
        _grpc.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), UserId, false))
            .ThrowsAsync(new CourseAuthorizationException("not yours"));

        await Assert.ThrowsAsync<CourseAuthorizationException>(() =>
            CreateService().AddLessonAsync(CourseId, ChapterId, new AddLessonDto { Title = "New" }, [], UserId, false));
    }

    [Fact]
    public async Task AppendLessonPartsAsync_KeepsExistingPartsAndAddsNewOnesAfterThem()
    {
        var lesson = new LessonDto
        {
            Id = 31,
            Title = "Lesson",
            Parts =
            [
                new LessonPartDto { Id = 2, PartType = LessonPartType.Video, SortOrder = 2, StorageObjectId = 77 },
                new LessonPartDto { Id = 1, PartType = LessonPartType.Text, SortOrder = 1, Html = "<p>First</p>" },
            ],
        };
        _grpc.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync(Course(lesson));
        IReadOnlyList<ReplaceLessonPartInputDto>? sent = null;
        _grpc.Setup(s => s.ReplaceLessonPartsAsync(CourseId, ChapterId, 31, It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .Callback<int, int, int, IReadOnlyList<ReplaceLessonPartInputDto>, int, bool>((_, _, _, parts, _, _) => sent = parts)
            .ReturnsAsync(Course(lesson));

        await CreateService().AppendLessonPartsAsync(CourseId, ChapterId, 31, [TextInput("<p>Added</p>")], UserId, false);

        Assert.NotNull(sent);
        Assert.Collection(sent,
            p => Assert.Equal("<p>First</p>", p.Html),
            p => { Assert.Equal(LessonPartType.Video, p.PartType); Assert.Equal(77, p.StorageObjectId); },
            p => Assert.Equal("<p>Added</p>", p.Html));
    }

    [Fact]
    public async Task AppendLessonPartsAsync_WhenLessonIsNotInTheChapter_ReturnsNull()
    {
        _grpc.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync(Course());

        var result = await CreateService().AppendLessonPartsAsync(CourseId, ChapterId, 500, [TextInput("x")], UserId, false);

        Assert.Null(result);
        _grpc.Verify(s => s.ReplaceLessonPartsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public void ToInput_ImagePartWithFiles_DropsTheLegacyStorageObjectId()
    {
        var part = new LessonPartDto
        {
            PartType = LessonPartType.Image,
            StorageObjectId = 3,
            Files =
            [
                new LessonPartFileDto { FileName = "b.png", StorageObjectId = 12, SortOrder = 2 },
                new LessonPartFileDto { FileName = "a.png", StorageObjectId = 11, SortOrder = 1 },
            ],
        };

        var input = CourseContentAuthoringService.ToInput(part);

        Assert.Null(input.StorageObjectId);
        Assert.Equal([11, 12], input.Files!.Select(f => f.StorageObjectId));
    }

    [Fact]
    public void ToInput_LegacySingleImage_KeepsTheStorageObjectId()
    {
        var input = CourseContentAuthoringService.ToInput(new LessonPartDto { PartType = LessonPartType.Image, StorageObjectId = 3 });

        Assert.Equal(3, input.StorageObjectId);
        Assert.Null(input.Files);
    }

    [Fact]
    public void ToInput_Quiz_KeepsQuestionAndOptionOrderAndThreshold()
    {
        var part = new LessonPartDto
        {
            PartType = LessonPartType.Quiz,
            QuizPassThresholdPercent = 80,
            QuizQuestions =
            [
                new QuizQuestionDto { Text = "Second", QuestionType = QuestionType.MultipleChoice, SortOrder = 2, Options = [] },
                new QuizQuestionDto
                {
                    Text = "First",
                    QuestionType = QuestionType.SingleChoice,
                    SortOrder = 1,
                    Options =
                    [
                        new QuizOptionDto { Text = "No", IsCorrect = false, SortOrder = 2 },
                        new QuizOptionDto { Text = "Yes", IsCorrect = true, SortOrder = 1 },
                    ],
                },
            ],
        };

        var input = CourseContentAuthoringService.ToInput(part);

        Assert.Equal(80, input.QuizPassThresholdPercent);
        Assert.Equal(["First", "Second"], input.QuizQuestions!.Select(q => q.Text));
        Assert.Equal(["Yes", "No"], input.QuizQuestions![0].Options.Select(o => o.Text));
        Assert.True(input.QuizQuestions![0].Options[0].IsCorrect);
    }

    [Fact]
    public void ToInput_CardsAndTabs_AreKeptInOrder()
    {
        var cards = CourseContentAuthoringService.ToInput(new LessonPartDto
        {
            PartType = LessonPartType.Cards,
            Cards = [new LessonCardDto { Title = "B", Description = "b", SortOrder = 2 }, new LessonCardDto { Title = "A", Description = "a", SortOrder = 1 }],
        });
        var tabs = CourseContentAuthoringService.ToInput(new LessonPartDto
        {
            PartType = LessonPartType.Tabs,
            Tabs = [new LessonTabDto { Title = "Two", Text = "2", SortOrder = 2 }, new LessonTabDto { Title = "One", Text = "1", SortOrder = 1 }],
        });

        Assert.Equal(["A", "B"], cards.Cards!.Select(c => c.Title));
        Assert.Equal(["One", "Two"], tabs.Tabs!.Select(t => t.Title));
        Assert.Null(cards.QuizQuestions);
    }
}

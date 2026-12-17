using LF.AppDomain.Models.Course.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Application.Services.CourseAuthoring;
using LF.McpServer.Auth;
using LF.McpServer.Tools;
using ModelContextProtocol;
using Moq;

namespace LF.McpServerTests.Tools;

public class CourseToolsTests
{
    private const int CourseId = 1;
    private const int ChapterId = 10;
    private const int LessonId = 31;
    private const int UserId = 5;

    private readonly Mock<ICourseContentAuthoringService> _authoring = new();
    private readonly Mock<IMcpCurrentUser> _user = new();

    public CourseToolsTests()
    {
        _user.SetupGet(u => u.UserId).Returns(UserId);
        _user.SetupGet(u => u.IsAdmin).Returns(false);
    }

    private CourseReadTools ReadTools() => new(_authoring.Object, _user.Object);
    private CourseWriteTools WriteTools() => new(_authoring.Object, _user.Object);

    private static CourseDetailDto Course(params LessonPartDto[] parts) => new()
    {
        Id = CourseId,
        Title = "Course",
        ShortIntroduction = "Intro",
        Description = "Description",
        CategoryName = "Backend",
        Chapters =
        [
            new ChapterDto
            {
                Id = ChapterId,
                Title = "Chapter",
                SortOrder = 1,
                Lessons = [new LessonDto { Id = LessonId, Title = "Lesson", Content = "legacy", SortOrder = 1, Parts = parts }],
            },
        ],
    };

    [Fact]
    public async Task GetCourse_PassesTheTokenUserAndMapsTheOutline()
    {
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false))
            .ReturnsAsync(Course(new LessonPartDto { PartType = LessonPartType.Text, Html = "<p>x</p>", SortOrder = 1 }));

        var outline = await ReadTools().GetCourseAsync(CourseId);

        var lesson = Assert.Single(Assert.Single(outline.Chapters).Lessons);
        Assert.Equal(LessonId, lesson.Id);
        Assert.Equal(["Text"], lesson.PartTypes);
        Assert.Equal("Backend", outline.Category);
    }

    [Fact]
    public async Task GetCourse_NotFound_ThrowsToolError()
    {
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync((CourseDetailDto?)null);

        var ex = await Assert.ThrowsAsync<McpException>(() => ReadTools().GetCourseAsync(CourseId));

        Assert.Equal($"Course {CourseId} was not found.", ex.Message);
    }

    [Fact]
    public async Task GetCourse_NotTheOwner_ThrowsToolError()
    {
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ThrowsAsync(new CourseAuthorizationException("internal detail"));

        var ex = await Assert.ThrowsAsync<McpException>(() => ReadTools().GetCourseAsync(CourseId));

        Assert.DoesNotContain("internal detail", ex.Message);
    }

    [Fact]
    public async Task ListMyCourses_ClampsThePageSize()
    {
        _authoring.Setup(s => s.ListCoursesAsync(1, 50, UserId, false)).ReturnsAsync(new PagedCoursesDto());

        var result = await ReadTools().ListMyCoursesAsync(page: 0, pageSize: 500);

        Assert.Equal((1, 50), (result.Page, result.PageSize));
    }

    [Fact]
    public async Task GetLesson_ReturnsPartsInTheShapeReplaceAccepts()
    {
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync(Course(
            new LessonPartDto
            {
                PartType = LessonPartType.Quiz,
                SortOrder = 2,
                QuizPassThresholdPercent = 70,
                QuizQuestions =
                [
                    new QuizQuestionDto
                    {
                        Text = "Q", QuestionType = QuestionType.SingleChoice, SortOrder = 1,
                        Options = [new QuizOptionDto { Text = "No", SortOrder = 2 }, new QuizOptionDto { Text = "Yes", IsCorrect = true, SortOrder = 1 }],
                    },
                ],
            },
            new LessonPartDto
            {
                PartType = LessonPartType.Image,
                SortOrder = 1,
                Files = [new LessonPartFileDto { FileName = "a.png", StorageObjectId = 11, StorageObjectContentType = "image/png", SortOrder = 1 }],
            }));

        var lesson = await ReadTools().GetLessonAsync(CourseId, LessonId);

        Assert.Equal(["Image", "Quiz"], lesson.Parts.Select(p => p.Type));
        Assert.Equal(11, lesson.Parts[0].Files![0].StorageObjectId);
        var question = Assert.Single(lesson.Parts[1].QuizQuestions!);
        Assert.Equal("SingleChoice", question.QuestionType);
        Assert.Equal(["Yes", "No"], question.Options.Select(o => o.Text));

        // What get_lesson returns must be accepted back by the input mapper unchanged.
        var roundTrip = LessonPartInputMapper.ToDtos([
            new McpLessonPart(lesson.Parts[1].Type, QuizQuestions: lesson.Parts[1].QuizQuestions, QuizPassThresholdPercent: lesson.Parts[1].QuizPassThresholdPercent),
        ]);
        Assert.Equal(QuestionType.SingleChoice, roundTrip[0].QuizQuestions![0].QuestionType);
        Assert.Equal(70, roundTrip[0].QuizPassThresholdPercent);
    }

    [Fact]
    public async Task GetLesson_UnknownLesson_ThrowsToolError()
    {
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync(Course());

        await Assert.ThrowsAsync<McpException>(() => ReadTools().GetLessonAsync(CourseId, 999));
    }

    [Fact]
    public async Task AddLesson_MapsPartsAndReturnsTheNewLesson()
    {
        IReadOnlyList<ReplaceLessonPartInputDto>? sent = null;
        _authoring.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.Is<AddLessonDto>(d => d.Title == "Lesson" && d.IncludeInPreview), It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .Callback<int, int, AddLessonDto, IReadOnlyList<ReplaceLessonPartInputDto>, int, bool>((_, _, _, parts, _, _) => sent = parts)
            .ReturnsAsync(new AddedLessonDto { LessonId = LessonId, Course = Course() });

        var result = await WriteTools().AddLessonAsync(CourseId, ChapterId, "Lesson", [new McpLessonPart("Text", Html: "<p>x</p>")], includeInPreview: true);

        Assert.Equal((LessonId, ChapterId), (result.LessonId, result.ChapterId));
        Assert.Equal(LessonPartType.Text, Assert.Single(sent!).PartType);
    }

    [Fact]
    public async Task AddLesson_PartsRejected_TellsTheClientWhichLessonToFix()
    {
        _authoring.Setup(s => s.AddLessonAsync(CourseId, ChapterId, It.IsAny<AddLessonDto>(), It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .ThrowsAsync(new LessonPartsRejectedException(LessonId, "Quiz questions require at least two options.", new ArgumentException()));

        var ex = await Assert.ThrowsAsync<McpException>(() =>
            WriteTools().AddLessonAsync(CourseId, ChapterId, "Lesson", [new McpLessonPart("Quiz")]));

        Assert.Contains($"Lesson {LessonId} was created", ex.Message);
        Assert.Contains("Quiz questions require at least two options.", ex.Message);
        Assert.Contains("replace_lesson_parts", ex.Message);
    }

    [Fact]
    public async Task AddLesson_UnknownPartType_FailsBeforeCallingTheService()
    {
        await Assert.ThrowsAsync<McpException>(() =>
            WriteTools().AddLessonAsync(CourseId, ChapterId, "Lesson", [new McpLessonPart("Slides")]));

        _authoring.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(typeof(ArgumentException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task ReplaceLessonParts_DomainRejection_BecomesToolErrorWithItsMessage(Type exceptionType)
    {
        var rejection = (Exception)Activator.CreateInstance(exceptionType, "Tab parts require between 2 and 8 tabs.")!;
        _authoring.Setup(s => s.ReplaceLessonPartsAsync(CourseId, ChapterId, LessonId, It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .ThrowsAsync(rejection);

        var ex = await Assert.ThrowsAsync<McpException>(() =>
            WriteTools().ReplaceLessonPartsAsync(CourseId, ChapterId, LessonId, [new McpLessonPart("Tabs")]));

        Assert.Equal(rejection.Message, ex.Message);
    }

    [Fact]
    public async Task ReplaceLessonParts_StripsTheParameterNameFromDomainMessages()
    {
        _authoring.Setup(s => s.ReplaceLessonPartsAsync(CourseId, ChapterId, LessonId, It.IsAny<IReadOnlyList<ReplaceLessonPartInputDto>>(), UserId, false))
            .ThrowsAsync(new ArgumentException("Tab lesson parts require between 2 and 8 tabs.", "tabs"));

        var ex = await Assert.ThrowsAsync<McpException>(() =>
            WriteTools().ReplaceLessonPartsAsync(CourseId, ChapterId, LessonId, [new McpLessonPart("Tabs")]));

        Assert.Equal("Tab lesson parts require between 2 and 8 tabs.", ex.Message);
    }

    [Fact]
    public async Task AppendLessonParts_RequiresAtLeastOnePart()
    {
        await Assert.ThrowsAsync<McpException>(() => WriteTools().AppendLessonPartsAsync(CourseId, ChapterId, LessonId, []));

        _authoring.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateLesson_KeepsTheLegacyLessonContent()
    {
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync(Course());
        _authoring.Setup(s => s.UpdateLessonAsync(CourseId, ChapterId, LessonId, It.IsAny<UpdateLessonDto>(), UserId, false)).ReturnsAsync(Course());

        await WriteTools().UpdateLessonAsync(CourseId, ChapterId, LessonId, "Renamed");

        _authoring.Verify(s => s.UpdateLessonAsync(CourseId, ChapterId, LessonId,
            It.Is<UpdateLessonDto>(d => d.Title == "Renamed" && d.Content == "legacy" && !d.IncludeInPreview), UserId, false));
    }

    [Fact]
    public async Task AddChapter_ReturnsTheIdOfTheChapterThatWasAdded()
    {
        var before = Course();
        var after = new CourseDetailDto
        {
            Id = CourseId,
            Title = "Course",
            ShortIntroduction = "Intro",
            Description = "Description",
            CategoryName = "Backend",
            Chapters = [.. before.Chapters, new ChapterDto { Id = 11, Title = "New", SortOrder = 2 }],
        };
        _authoring.Setup(s => s.GetCourseAsync(CourseId, UserId, false)).ReturnsAsync(before);
        _authoring.Setup(s => s.AddChapterAsync(CourseId, "New", UserId, false)).ReturnsAsync(after);

        var result = await WriteTools().AddChapterAsync(CourseId, "New");

        Assert.Equal(11, result.ChapterId);
        Assert.Equal(2, result.Course.Chapters.Count);
    }
}

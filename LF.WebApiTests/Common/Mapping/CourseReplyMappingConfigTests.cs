using Google.Protobuf.WellKnownTypes;
using LF.Application.ModelDto.Course;
using LF.CourseService;
using LF.Infrastructure.Services.Course;
using Mapster;
using AppCoverColor = LF.AppDomain.Models.Course.Enums.CourseCoverColor;
using AppCoverType = LF.AppDomain.Models.Course.Enums.CourseCoverType;
using AppEnrollmentMode = LF.AppDomain.Models.Course.Enums.CourseEnrollmentMode;
using AppPartType = LF.AppDomain.Models.Course.Enums.LessonPartType;
using AppPricingType = LF.AppDomain.Models.Course.Enums.CoursePricingType;
using AppQuestionType = LF.AppDomain.Models.Course.Enums.QuestionType;

namespace LF.WebApiTests.Common.Mapping;

public class CourseReplyMappingConfigTests
{
    private static readonly DateTime CreatedAt = new(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);

    private static TypeAdapterConfig CreateConfig()
    {
        var config = new TypeAdapterConfig();
        new CourseReplyMappingConfig().Register(config);
        return config;
    }

    [Fact]
    public void Adapt_CourseDetailReplyToCourseDetailDto_MapsNestedContentAndParsesPrice()
    {
        var reply = new CourseDetailReply
        {
            Id = 11,
            Title = "Intro",
            ShortIntroduction = "short",
            Description = "long",
            IsPublished = true,
            CategoryId = 2,
            CategoryName = "Management",
            CreatedByUserId = 5,
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
            CoverType = CourseCoverType.Color,
            CoverColor = CourseCoverColor.Amber,
            CoverImageKey = "covers/11.png",
            CoverImageContentType = "image/png",
            PricingType = CoursePricingType.Paid,
            PriceRub = "1990.50",
            EnrollmentMode = CourseEnrollmentMode.Open,
            IsScormCourse = true,
            ScormPackageObjectKey = "scorm-packages/abc.zip",
            ScormLaunchPath = "index.html",
            ScormManifestTitle = "Kanban",
            Chapters =
            {
                new ChapterReply
                {
                    Id = 1,
                    Title = "Chapter 1",
                    SortOrder = 0,
                    Lessons =
                    {
                        new LessonReply
                        {
                            Id = 10,
                            Title = "Lesson 1",
                            Content = "<p>x</p>",
                            IncludeInPreview = true,
                            SortOrder = 0,
                            Parts =
                            {
                                new LessonPartReply
                                {
                                    Id = 100,
                                    PartType = LessonPartType.Quiz,
                                    SortOrder = 0,
                                    Html = "<p>q</p>",
                                    QuizPassThresholdPercent = 80,
                                    QuizQuestions =
                                    {
                                        new QuizQuestionReply
                                        {
                                            Id = 1000,
                                            Text = "Q?",
                                            QuestionType = QuestionType.SingleChoice,
                                            SortOrder = 0,
                                            Options = { new QuizOptionReply { Id = 1, Text = "A", IsCorrect = true, SortOrder = 0 } },
                                        },
                                    },
                                    Files =
                                    {
                                        new LessonPartFileReply
                                        {
                                            Id = 200,
                                            FileName = "a.pdf",
                                            SortOrder = 0,
                                            StorageObjectId = 9,
                                            StorageObjectKey = "files/a.pdf",
                                            StorageObjectContentType = "application/pdf",
                                            StorageObjectSizeBytes = 123,
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        };

        var result = reply.Adapt<CourseDetailDto>(CreateConfig());

        Assert.Equal(11, result.Id);
        Assert.Equal("Intro", result.Title);
        Assert.Equal("short", result.ShortIntroduction);
        Assert.Equal("long", result.Description);
        Assert.True(result.IsPublished);
        Assert.Equal(2, result.CategoryId);
        Assert.Equal("Management", result.CategoryName);
        Assert.Equal(5, result.CreatedByUserId);
        Assert.Equal(CreatedAt, result.CreatedAt);
        Assert.Equal(AppCoverType.Color, result.CoverType);
        Assert.Equal(AppCoverColor.Amber, result.CoverColor);
        Assert.Equal("covers/11.png", result.CoverImageKey);
        Assert.Equal("image/png", result.CoverImageContentType);
        Assert.Equal(AppPricingType.Paid, result.PricingType);
        Assert.Equal(1990.50m, result.Price);
        Assert.Equal(AppEnrollmentMode.Open, result.EnrollmentMode);
        Assert.True(result.IsScormCourse);
        Assert.Equal("scorm-packages/abc.zip", result.ScormPackageObjectKey);
        Assert.Equal("index.html", result.ScormLaunchPath);
        Assert.Equal("Kanban", result.ScormManifestTitle);

        var chapter = Assert.Single(result.Chapters);
        Assert.Equal(1, chapter.Id);
        Assert.Equal("Chapter 1", chapter.Title);

        var lesson = Assert.Single(chapter.Lessons);
        Assert.Equal(10, lesson.Id);
        Assert.Equal("Lesson 1", lesson.Title);
        Assert.Equal("<p>x</p>", lesson.Content);
        Assert.True(lesson.IncludeInPreview);

        var part = Assert.Single(lesson.Parts);
        Assert.Equal(100, part.Id);
        Assert.Equal(AppPartType.Quiz, part.PartType);
        Assert.Equal("<p>q</p>", part.Html);
        Assert.Equal(80, part.QuizPassThresholdPercent);

        var question = Assert.Single(part.QuizQuestions);
        Assert.Equal("Q?", question.Text);
        Assert.Equal(AppQuestionType.SingleChoice, question.QuestionType);
        var option = Assert.Single(question.Options);
        Assert.Equal("A", option.Text);
        Assert.True(option.IsCorrect);

        var file = Assert.Single(part.Files);
        Assert.Equal("a.pdf", file.FileName);
        Assert.Equal(9, file.StorageObjectId);
        Assert.Equal("files/a.pdf", file.StorageObjectKey);
        Assert.Equal("application/pdf", file.StorageObjectContentType);
        Assert.Equal(123, file.StorageObjectSizeBytes);
    }

    [Fact]
    public void Adapt_CourseDetailReplyToCourseDetailDto_WithoutPriceAndCover_LeavesThemUnset()
    {
        var reply = new CourseDetailReply
        {
            Id = 1,
            Title = "Free course",
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
            PricingType = CoursePricingType.Free,
        };

        var result = reply.Adapt<CourseDetailDto>(CreateConfig());

        Assert.Null(result.Price);
        Assert.Null(result.CoverImageKey);
        Assert.Null(result.CoverImageContentType);
        Assert.Equal(AppCoverType.None, result.CoverType);
        Assert.Equal(AppCoverColor.Coral, result.CoverColor);
        Assert.Empty(result.Chapters);
    }

    [Fact]
    public void Adapt_CourseSummaryReplyToCourseSummaryDto_MapsSummaryFields()
    {
        var reply = new CourseSummaryReply
        {
            Id = 11,
            Title = "Intro",
            ChapterCount = 3,
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
            PricingType = CoursePricingType.Paid,
            PriceRub = "1990.5",
            IsPublished = false,
        };

        var result = reply.Adapt<CourseSummaryDto>(CreateConfig());

        Assert.Equal(11, result.Id);
        Assert.Equal("Intro", result.Title);
        Assert.Equal(3, result.ChapterCount);
        Assert.Equal(CreatedAt, result.CreatedAt);
        Assert.False(result.IsPublished);
        Assert.Equal(1990.5m, result.Price);
        Assert.Null(result.AuthorEmail);
        Assert.Null(result.AuthorFirstName);
        Assert.Null(result.AuthorLastName);
    }

    [Fact]
    public void Adapt_CreateCourseDtoToCreateCourseRequest_WritesPriceAsInvariantText()
    {
        var dto = new CreateCourseDto
        {
            Title = "Intro",
            ShortIntroduction = "short",
            Description = "long",
            CategoryId = 2,
            PricingType = AppPricingType.Paid,
            Price = 1990.5m,
            EnrollmentMode = AppEnrollmentMode.Managed,
            CoverType = AppCoverType.Color,
            CoverColor = AppCoverColor.Ocean,
            CoverImageStorageObjectId = 9,
        };

        var request = dto.Adapt<CreateCourseRequest>(CreateConfig());

        Assert.Equal("Intro", request.Title);
        Assert.Equal("short", request.ShortIntroduction);
        Assert.Equal("long", request.Description);
        Assert.Equal(2, request.CategoryId);
        Assert.Equal(0, request.CreatedByUserId);
        Assert.Equal(CoursePricingType.Paid, request.PricingType);
        Assert.Equal("1990.5", request.PriceRub);
        Assert.Equal(CourseEnrollmentMode.Managed, request.EnrollmentMode);
        Assert.Equal(CourseCoverType.Color, request.CoverType);
        Assert.Equal(CourseCoverColor.Ocean, request.CoverColor);
        Assert.Equal(9, request.CoverImageStorageObjectId);
    }

    [Fact]
    public void Adapt_CreateCourseDtoToCreateCourseRequest_WithoutPrice_LeavesPriceRubUnset()
    {
        var dto = new CreateCourseDto
        {
            Title = "Free",
            ShortIntroduction = "short",
            Description = "long",
            CategoryId = 2,
            PricingType = AppPricingType.Free,
        };

        var request = dto.Adapt<CreateCourseRequest>(CreateConfig());

        Assert.Null(request.PriceRub);
        Assert.Null(request.CoverImageStorageObjectId);
    }

    [Fact]
    public void Adapt_UpdateCourseDetailsDtoToUpdateCourseDetailsRequest_WritesPriceAsInvariantText()
    {
        var dto = new UpdateCourseDetailsDto
        {
            Title = "Intro",
            ShortIntroduction = "short",
            Description = "long",
            CategoryId = 2,
            PricingType = AppPricingType.Paid,
            Price = 500m,
            EnrollmentMode = AppEnrollmentMode.Open,
        };

        var request = dto.Adapt<UpdateCourseDetailsRequest>(CreateConfig());

        Assert.Equal("Intro", request.Title);
        Assert.Equal(2, request.CategoryId);
        Assert.Equal("500", request.PriceRub);
        Assert.Equal(CourseEnrollmentMode.Open, request.EnrollmentMode);
        Assert.Equal(0, request.CourseId);
        Assert.Equal(0, request.ActingUserId);
        Assert.False(request.ActingIsAdmin);
    }
}

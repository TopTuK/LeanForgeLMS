using Google.Protobuf.WellKnownTypes;
using LF.Application.ModelDto.Enrollment;
using LF.CourseService;
using LF.Infrastructure.Services.Enrollment;
using Mapster;
using AppEnrollmentStatus = LF.AppDomain.Models.Course.Enums.EnrollmentStatus;
using AppPartType = LF.AppDomain.Models.Course.Enums.LessonPartType;

namespace LF.WebApiTests.Common.Mapping;

public class EnrollmentReplyMappingConfigTests
{
    private static readonly DateTime EnrolledAt = new(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
    private static readonly DateTime CompletedAt = new(2026, 4, 5, 6, 7, 8, DateTimeKind.Utc);

    private static TypeAdapterConfig CreateConfig()
    {
        var config = new TypeAdapterConfig();
        new EnrollmentReplyMappingConfig().Register(config);
        return config;
    }

    [Fact]
    public void Adapt_EnrollmentDetailReplyToEnrollmentDetailDto_MapsNestedProgressAndCompletion()
    {
        var reply = new EnrollmentDetailReply
        {
            Id = 3,
            CourseId = 11,
            CourseTitle = "Intro",
            CourseDescription = "long",
            EnrolledAt = Timestamp.FromDateTime(EnrolledAt),
            CompletedAt = Timestamp.FromDateTime(CompletedAt),
            Status = EnrollmentStatus.Active,
            PricePaid = "990",
            IsCourseUnavailable = true,
            Chapters =
            {
                new EnrollmentChapterReply
                {
                    Id = 1,
                    Title = "Chapter 1",
                    SortOrder = 0,
                    Lessons =
                    {
                        new EnrollmentLessonReply
                        {
                            Id = 10,
                            Title = "Lesson 1",
                            Content = "<p>x</p>",
                            SortOrder = 0,
                            IsCompleted = true,
                            Parts =
                            {
                                new LessonPartReply
                                {
                                    Id = 100,
                                    PartType = LessonPartType.Image,
                                    SortOrder = 0,
                                    StorageObjectId = 9,
                                    StorageObjectKey = "files/a.png",
                                    StorageObjectContentType = "image/png",
                                },
                            },
                        },
                    },
                },
            },
        };

        var result = reply.Adapt<EnrollmentDetailDto>(CreateConfig());

        Assert.Equal(3, result.Id);
        Assert.Equal(11, result.CourseId);
        Assert.Equal("Intro", result.CourseTitle);
        Assert.Equal("long", result.CourseDescription);
        Assert.Equal(EnrolledAt, result.EnrolledAt);
        Assert.Equal(CompletedAt, result.CompletedAt);
        Assert.Equal(AppEnrollmentStatus.Active, result.Status);
        Assert.Equal(990m, result.PricePaid);
        Assert.True(result.IsCourseUnavailable);

        var chapter = Assert.Single(result.Chapters);
        Assert.Equal("Chapter 1", chapter.Title);

        var lesson = Assert.Single(chapter.Lessons);
        Assert.Equal(10, lesson.Id);
        Assert.True(lesson.IsCompleted);

        var part = Assert.Single(lesson.Parts);
        Assert.Equal(AppPartType.Image, part.PartType);
        Assert.Null(part.Html);
        Assert.Equal(9, part.StorageObjectId);
        Assert.Equal("files/a.png", part.StorageObjectKey);
    }

    [Fact]
    public void Adapt_EnrollmentDetailReplyToEnrollmentDetailDto_WhenNotCompleted_LeavesCompletedAtNull()
    {
        var reply = new EnrollmentDetailReply
        {
            Id = 3,
            EnrolledAt = Timestamp.FromDateTime(EnrolledAt),
            Status = EnrollmentStatus.PendingPayment,
            PricePaid = "",
        };

        var result = reply.Adapt<EnrollmentDetailDto>(CreateConfig());

        Assert.Null(result.CompletedAt);
        Assert.Equal(AppEnrollmentStatus.PendingPayment, result.Status);
        Assert.Equal(0m, result.PricePaid);
        Assert.Empty(result.Chapters);
    }

    [Fact]
    public void Adapt_EnrollmentSummaryReplyToEnrollmentSummaryDto_MapsProgressFields()
    {
        var reply = new EnrollmentSummaryReply
        {
            Id = 3,
            CourseId = 11,
            CourseTitle = "Intro",
            CourseShortIntroduction = "short",
            CategoryName = "Management",
            TotalLessonCount = 8,
            CompletedLessonCount = 2,
            ProgressPercent = 25,
            EnrolledAt = Timestamp.FromDateTime(EnrolledAt),
            Status = EnrollmentStatus.Active,
            PricePaid = "990",
            IsCourseUnavailable = false,
        };

        var result = reply.Adapt<EnrollmentSummaryDto>(CreateConfig());

        Assert.Equal(3, result.Id);
        Assert.Equal("Intro", result.CourseTitle);
        Assert.Equal("short", result.CourseShortIntroduction);
        Assert.Equal("Management", result.CategoryName);
        Assert.Equal(8, result.TotalLessonCount);
        Assert.Equal(2, result.CompletedLessonCount);
        Assert.Equal(25, result.ProgressPercent);
        Assert.Equal(EnrolledAt, result.EnrolledAt);
        Assert.Null(result.CompletedAt);
        Assert.Equal(AppEnrollmentStatus.Active, result.Status);
        Assert.Equal(990m, result.PricePaid);
        Assert.False(result.IsCourseUnavailable);
    }

    [Fact]
    public void Adapt_CourseCatalogItemReplyToCourseCatalogItemDto_ParsesPrice()
    {
        var reply = new CourseCatalogItemReply
        {
            Id = 11,
            Title = "Intro",
            LessonCount = 4,
            CategoryId = 2,
            CategoryName = "Management",
            PriceRub = "500",
        };

        var result = reply.Adapt<CourseCatalogItemDto>(CreateConfig());

        Assert.Equal(11, result.Id);
        Assert.Equal("Intro", result.Title);
        Assert.Equal(4, result.LessonCount);
        Assert.Equal(500m, result.Price);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Adapt_CourseCatalogItemReplyToCourseCatalogItemDto_WithoutPrice_LeavesItNull(string? priceRub)
    {
        var reply = new CourseCatalogItemReply { Id = 11, Title = "Intro", PriceRub = priceRub };

        var result = reply.Adapt<CourseCatalogItemDto>(CreateConfig());

        Assert.Null(result.Price);
    }

    [Fact]
    public void Adapt_CoursePreviewReplyToCoursePreviewDto_MapsEnrollmentStatusAndNestedPreview()
    {
        var reply = new CoursePreviewReply
        {
            Id = 11,
            Title = "Intro",
            Description = "long",
            LessonCount = 4,
            IsEnrolled = true,
            EnrollmentId = 3,
            EnrollmentStatus = EnrollmentStatus.PendingPayment,
            PriceRub = "750",
            Chapters =
            {
                new CoursePreviewChapterReply
                {
                    Id = 1,
                    Title = "Chapter 1",
                    SortOrder = 0,
                    Lessons =
                    {
                        new CoursePreviewLessonReply
                        {
                            Id = 10,
                            Title = "Lesson 1",
                            SortOrder = 0,
                            IncludeInPreview = true,
                            Content = "<p>x</p>",
                            Parts = { new LessonPartReply { Id = 100, PartType = LessonPartType.Text, SortOrder = 0, Html = "<p>x</p>" } },
                        },
                    },
                },
            },
        };

        var result = reply.Adapt<CoursePreviewDto>(CreateConfig());

        Assert.Equal(11, result.Id);
        Assert.Equal(4, result.LessonCount);
        Assert.True(result.IsEnrolled);
        Assert.Equal(3, result.EnrollmentId);
        Assert.Equal(AppEnrollmentStatus.PendingPayment, result.EnrollmentStatus);
        Assert.Equal(750m, result.Price);

        var chapter = Assert.Single(result.Chapters);
        var lesson = Assert.Single(chapter.Lessons);
        Assert.Equal("<p>x</p>", lesson.Content);
        var part = Assert.Single(lesson.Parts);
        Assert.Equal("<p>x</p>", part.Html);
    }

    [Fact]
    public void Adapt_CoursePreviewReplyToCoursePreviewDto_WithoutEnrollment_LeavesStatusNull()
    {
        var reply = new CoursePreviewReply { Id = 11, Title = "Intro", PriceRub = "750" };

        var result = reply.Adapt<CoursePreviewDto>(CreateConfig());

        Assert.False(result.IsEnrolled);
        Assert.Null(result.EnrollmentId);
        Assert.Null(result.EnrollmentStatus);
        Assert.Equal(750m, result.Price);
    }
}

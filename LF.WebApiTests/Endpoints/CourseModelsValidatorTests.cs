using LF.AppDomain.Models.Course.Enums;
using LF.WebApi.Endpoints;

namespace LF.WebApiTests.Endpoints;

public class CourseModelsValidatorTests
{
    private static CreateCourseRequest ValidCreateCourse() => new(
        Title: "Intro to Lean",
        ShortIntroduction: "A short intro.",
        Description: "The full description.",
        CategoryId: 1,
        CoverType: nameof(CourseCoverType.None),
        CoverColor: null,
        CoverImageStorageObjectId: null,
        PricingType: nameof(CoursePricingType.Free),
        Price: null,
        EnrollmentMode: nameof(CourseEnrollmentMode.Open));

    private static UpdateCourseRequest ValidUpdateCourse() => new(
        Title: "Intro to Lean",
        ShortIntroduction: "A short intro.",
        Description: "The full description.",
        CategoryId: 1,
        CoverType: nameof(CourseCoverType.Color),
        CoverColor: nameof(CourseCoverColor.Ocean),
        CoverImageStorageObjectId: null,
        PricingType: nameof(CoursePricingType.Free),
        Price: null,
        EnrollmentMode: nameof(CourseEnrollmentMode.Managed));

    [Fact]
    public void UpdateCourse_Valid_Passes()
    {
        Assert.True(new UpdateCourseRequestValidator().Validate(ValidUpdateCourse()).IsValid);
    }

    // An unchanged image cover is sent without a storage object id — the course keeps its current image.
    [Fact]
    public void UpdateCourse_ImageCoverWithoutId_Passes()
    {
        var result = new UpdateCourseRequestValidator().Validate(
            ValidUpdateCourse() with { CoverType = nameof(CourseCoverType.Image), CoverColor = null, CoverImageStorageObjectId = null });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UpdateCourse_ImageCoverWithNonPositiveId_Fails()
    {
        var result = new UpdateCourseRequestValidator().Validate(
            ValidUpdateCourse() with { CoverType = nameof(CourseCoverType.Image), CoverImageStorageObjectId = 0 });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCourseRequest.CoverImageStorageObjectId));
    }

    [Fact]
    public void UpdateCourse_PaidWithoutPrice_Fails()
    {
        var result = new UpdateCourseRequestValidator().Validate(
            ValidUpdateCourse() with { PricingType = nameof(CoursePricingType.Paid), Price = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCourseRequest.Price));
    }

    [Fact]
    public void UpdateCourse_UnknownEnrollmentMode_Fails()
    {
        var result = new UpdateCourseRequestValidator().Validate(ValidUpdateCourse() with { EnrollmentMode = "InviteOnly" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCourseRequest.EnrollmentMode));
    }

    [Fact]
    public void UpdateCourse_ColorCoverWithoutColor_Fails()
    {
        var result = new UpdateCourseRequestValidator().Validate(ValidUpdateCourse() with { CoverColor = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCourseRequest.CoverColor));
    }

    [Fact]
    public void UpdateCourse_NumericColorCoverWithoutColor_Fails()
    {
        var result = new UpdateCourseRequestValidator().Validate(
            ValidUpdateCourse() with { CoverType = "1", CoverColor = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCourseRequest.CoverColor));
    }

    [Fact]
    public void UpdateCourse_NumericImageCoverWithNonPositiveId_Fails()
    {
        var result = new UpdateCourseRequestValidator().Validate(
            ValidUpdateCourse() with { CoverType = "2", CoverImageStorageObjectId = 0 });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCourseRequest.CoverImageStorageObjectId));
    }

    [Fact]
    public void CreateCourse_PaidWithoutPrice_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(
            ValidCreateCourse() with { PricingType = nameof(CoursePricingType.Paid), Price = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.Price));
    }

    [Fact]
    public void CreateCourse_PaidWithPrice_Passes()
    {
        var result = new CreateCourseRequestValidator().Validate(
            ValidCreateCourse() with { PricingType = nameof(CoursePricingType.Paid), Price = 1990m });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void CreateCourse_UnknownPricingType_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { PricingType = "Trial" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.PricingType));
    }

    [Fact]
    public void CreateCourse_UnknownEnrollmentMode_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { EnrollmentMode = "Invite" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.EnrollmentMode));
    }

    [Fact]
    public void CreateCourse_ValidRequest_Passes()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse());

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void CreateCourse_MissingTitle_Fails(string? title)
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { Title = title! });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.Title));
    }

    [Fact]
    public void CreateCourse_TitleTooLong_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { Title = new string('a', 201) });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateCourse_ShortIntroductionTooLong_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { ShortIntroduction = new string('a', 501) });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateCourse_CategoryIdNotPositive_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { CategoryId = 0 });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.CategoryId));
    }

    [Fact]
    public void CreateCourse_UnknownCoverType_Fails()
    {
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { CoverType = "Rainbow" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.CoverType));
    }

    [Fact]
    public void CreateCourse_ColorCoverWithoutValidColor_Fails()
    {
        var request = ValidCreateCourse() with { CoverType = nameof(CourseCoverType.Color), CoverColor = "Purple" };

        var result = new CreateCourseRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.CoverColor));
    }

    [Fact]
    public void CreateCourse_ColorCoverWithValidColor_Passes()
    {
        var request = ValidCreateCourse() with { CoverType = nameof(CourseCoverType.Color), CoverColor = nameof(CourseCoverColor.Ocean) };

        var result = new CreateCourseRequestValidator().Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void CreateCourse_CoverTypeIsCaseSensitive_LowercaseFails()
    {
        // The CoverType rule uses Enum.TryParse without ignoreCase (unlike the endpoint's Enum.Parse),
        // so a lowercased value is rejected at validation time.
        var result = new CreateCourseRequestValidator().Validate(ValidCreateCourse() with { CoverType = "none" });

        Assert.False(result.IsValid);
    }

    // The endpoints parse enum values with Enum.Parse, which also accepts numeric names such as "1",
    // so the conditional rules have to look at the parsed value rather than compare the raw string.
    [Theory]
    [InlineData(nameof(CourseCoverType.Color))]
    [InlineData("1")]
    public void CreateCourse_ColorCoverWithoutColor_Fails(string coverType)
    {
        var result = new CreateCourseRequestValidator().Validate(
            ValidCreateCourse() with { CoverType = coverType, CoverColor = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.CoverColor));
    }

    [Theory]
    [InlineData(nameof(CourseCoverType.Image))]
    [InlineData("2")]
    public void CreateCourse_ImageCoverWithoutStorageObjectId_PassesBecauseComparisonRulesSkipNulls(string coverType)
    {
        // Pre-existing behaviour, kept as documentation: GreaterThan(0) does not fail on a null id,
        // so an Image cover without an id is accepted with or without a numeric cover type.
        var result = new CreateCourseRequestValidator().Validate(
            ValidCreateCourse() with { CoverType = coverType, CoverImageStorageObjectId = null });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(nameof(CoursePricingType.Paid))]
    [InlineData("2")]
    public void CreateCourse_PaidPricingTypeWithoutPrice_Fails(string pricingType)
    {
        var result = new CreateCourseRequestValidator().Validate(
            ValidCreateCourse() with { PricingType = pricingType, Price = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.Price));
    }

    [Theory]
    [InlineData(nameof(CourseCoverType.Image))]
    [InlineData("2")]
    public void CreateCourse_ImageCoverWithNonPositiveStorageObjectId_Fails(string coverType)
    {
        var request = ValidCreateCourse() with { CoverType = coverType, CoverImageStorageObjectId = 0 };

        var result = new CreateCourseRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCourseRequest.CoverImageStorageObjectId));
    }

    [Fact]
    public void CreateCourse_ImageCoverWithStorageObjectId_Passes()
    {
        var request = ValidCreateCourse() with { CoverType = nameof(CourseCoverType.Image), CoverImageStorageObjectId = 42 };

        var result = new CreateCourseRequestValidator().Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void AddChapter_MissingTitle_Fails(string? title)
    {
        var result = new AddChapterRequestValidator().Validate(new AddChapterRequest(title!));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void AddChapter_ValidTitle_Passes()
    {
        var result = new AddChapterRequestValidator().Validate(new AddChapterRequest("Chapter 1"));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void RenameChapter_TitleTooLong_Fails()
    {
        var result = new RenameChapterRequestValidator().Validate(new RenameChapterRequest(new string('a', 201)));

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("Up", true)]
    [InlineData("Down", true)]
    [InlineData("up", false)]
    [InlineData("Sideways", false)]
    [InlineData("", false)]
    public void Move_DirectionValidity(string direction, bool expectedValid)
    {
        var result = new MoveRequestValidator().Validate(new MoveRequest(direction));

        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void AddLesson_MissingTitle_Fails()
    {
        var result = new AddLessonRequestValidator().Validate(new AddLessonRequest("", "content", false));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void AddLesson_NullContent_Passes()
    {
        var result = new AddLessonRequestValidator().Validate(new AddLessonRequest("Lesson 1", null, true));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UpdateLesson_TitleTooLong_Fails()
    {
        var result = new UpdateLessonRequestValidator().Validate(new UpdateLessonRequest(new string('a', 201), null, false));

        Assert.False(result.IsValid);
    }
}

using FluentValidation;
using LF.AppDomain.Entities.Course;
using LF.AppDomain.Models.Course.Enums;
using LF.AppDomain.Models.Storage.Enums;
using LF.Application.Services.Scorm;
using Microsoft.AspNetCore.Http;

namespace LF.WebApi.Endpoints;

public sealed record CategoryResponse(int Id, string Name, bool IsDefault);

public sealed record QuizOptionResponse(int Id, string Text, bool? IsCorrect, int SortOrder);

public sealed record QuizQuestionResponse(int Id, string Text, string QuestionType, int SortOrder, IReadOnlyList<QuizOptionResponse> Options);

public sealed record LessonPartFileResponse(int Id, string FileName, int StorageObjectId, long SizeBytes, string ContentType, string DownloadUrl);

public sealed record LessonCardResponse(int Id, string Title, string Description, int SortOrder);

public sealed record LessonTabResponse(int Id, string Title, string Text, int SortOrder);

public sealed record LessonPartResponse(
    int Id,
    string PartType,
    int SortOrder,
    string? Html,
    int? StorageObjectId,
    string? MediaUrl,
    IReadOnlyList<QuizQuestionResponse>? QuizQuestions = null,
    int? QuizPassThresholdPercent = null,
    IReadOnlyList<LessonPartFileResponse>? Files = null,
    IReadOnlyList<LessonCardResponse>? Cards = null,
    IReadOnlyList<LessonTabResponse>? Tabs = null);

public sealed record LessonResponse(int Id, string Title, string Content, bool IncludeInPreview, int SortOrder, IReadOnlyList<LessonPartResponse> Parts);

public sealed record ChapterResponse(int Id, string Title, int SortOrder, IReadOnlyList<LessonResponse> Lessons);

public sealed record CourseDetailResponse(
    int Id,
    string Title,
    string ShortIntroduction,
    string Description,
    string CoverType,
    string? CoverColor,
    string? CoverImageUrl,
    bool IsPublished,
    bool IsScormCourse,
    string? ScormLaunchUrl,
    int CategoryId,
    string CategoryName,
    int CreatedByUserId,
    DateTime CreatedAt,
    IReadOnlyList<ChapterResponse> Chapters,
    string PricingType,
    decimal? Price,
    string EnrollmentMode);

public sealed record CourseSummaryResponse(
    int Id,
    string Title,
    string ShortIntroduction,
    string CoverType,
    string? CoverColor,
    string? CoverImageUrl,
    bool IsPublished,
    int CategoryId,
    string CategoryName,
    int CreatedByUserId,
    DateTime CreatedAt,
    int ChapterCount,
    string PricingType,
    decimal? Price,
    string EnrollmentMode);

public sealed record PagedCoursesResponse(IReadOnlyList<CourseSummaryResponse> Items, int TotalCount, int Page, int PageSize);

public sealed class ImportCourseForm
{
    public IFormFile? File { get; set; }
    public string? Title { get; set; }
    public string? ShortIntroduction { get; set; }
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public string? CoverType { get; set; }
    public string? CoverColor { get; set; }
    public int? CoverImageStorageObjectId { get; set; }
    public string? PricingType { get; set; }
    public decimal? Price { get; set; }
    public string? EnrollmentMode { get; set; }

    public CreateCourseRequest ToRequest() => new(
        Title ?? string.Empty,
        ShortIntroduction ?? string.Empty,
        Description ?? string.Empty,
        CategoryId,
        CoverType ?? string.Empty,
        CoverColor,
        CoverImageStorageObjectId,
        PricingType ?? string.Empty,
        Price,
        EnrollmentMode ?? string.Empty);
}

public sealed record CreateCourseRequest(
    string Title,
    string ShortIntroduction,
    string Description,
    int CategoryId,
    string CoverType,
    string? CoverColor,
    int? CoverImageStorageObjectId,
    string PricingType,
    decimal? Price,
    string EnrollmentMode);

public sealed class CreateCourseRequestValidator : AbstractValidator<CreateCourseRequest>
{
    private const decimal MaxPrice = 10_000_000m;

    public CreateCourseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ShortIntroduction).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Description).NotEmpty();
        RuleFor(x => x.CategoryId).GreaterThan(0);

        RuleFor(x => x.PricingType).Must(t => Enum.TryParse<CoursePricingType>(t, ignoreCase: true, out _))
            .WithMessage("Pricing type must be Free or Paid.");

        RuleFor(x => x.EnrollmentMode).Must(m => Enum.TryParse<CourseEnrollmentMode>(m, ignoreCase: true, out _))
            .WithMessage("Enrollment mode must be Open or Managed.");

        RuleFor(x => x.Price).NotNull().GreaterThan(0).LessThanOrEqualTo(MaxPrice)
            .When(x => Enum.TryParse<CoursePricingType>(x.PricingType, ignoreCase: true, out var pricingType) && pricingType == CoursePricingType.Paid)
            .WithMessage("A paid course requires a price between 0 and 10000000 rubles.");

        RuleFor(x => x.CoverType).Must(t => Enum.TryParse<CourseCoverType>(t, out _))
            .WithMessage("Cover type must be one of None, Color, Image.");

        RuleFor(x => x.CoverColor).Must(c => Enum.TryParse<CourseCoverColor>(c, out _))
            .When(x => Enum.TryParse<CourseCoverType>(x.CoverType, out var coverType) && coverType == CourseCoverType.Color)
            .WithMessage("A valid cover color is required when cover type is Color.");

        RuleFor(x => x.CoverImageStorageObjectId).GreaterThan(0)
            .When(x => Enum.TryParse<CourseCoverType>(x.CoverType, out var coverType) && coverType == CourseCoverType.Image)
            .WithMessage("A cover image storage object id is required when cover type is Image.");
    }
}

// CoverImageStorageObjectId may be null with an Image cover: the course keeps its current image.
public sealed record UpdateCourseRequest(
    string Title,
    string ShortIntroduction,
    string Description,
    int CategoryId,
    string CoverType,
    string? CoverColor,
    int? CoverImageStorageObjectId,
    string PricingType,
    decimal? Price,
    string EnrollmentMode);

public sealed class UpdateCourseRequestValidator : AbstractValidator<UpdateCourseRequest>
{
    private const decimal MaxPrice = 10_000_000m;

    public UpdateCourseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ShortIntroduction).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Description).NotEmpty();
        RuleFor(x => x.CategoryId).GreaterThan(0);

        RuleFor(x => x.PricingType).Must(t => Enum.TryParse<CoursePricingType>(t, ignoreCase: true, out _))
            .WithMessage("Pricing type must be Free or Paid.");

        RuleFor(x => x.EnrollmentMode).Must(m => Enum.TryParse<CourseEnrollmentMode>(m, ignoreCase: true, out _))
            .WithMessage("Enrollment mode must be Open or Managed.");

        RuleFor(x => x.Price).NotNull().GreaterThan(0).LessThanOrEqualTo(MaxPrice)
            .When(x => Enum.TryParse<CoursePricingType>(x.PricingType, ignoreCase: true, out var pricingType) && pricingType == CoursePricingType.Paid)
            .WithMessage("A paid course requires a price between 0 and 10000000 rubles.");

        RuleFor(x => x.CoverType).Must(t => Enum.TryParse<CourseCoverType>(t, out _))
            .WithMessage("Cover type must be one of None, Color, Image.");

        RuleFor(x => x.CoverColor).Must(c => Enum.TryParse<CourseCoverColor>(c, out _))
            .When(x => Enum.TryParse<CourseCoverType>(x.CoverType, out var coverType) && coverType == CourseCoverType.Color)
            .WithMessage("A valid cover color is required when cover type is Color.");

        RuleFor(x => x.CoverImageStorageObjectId).GreaterThan(0)
            .When(x => Enum.TryParse<CourseCoverType>(x.CoverType, out var coverType) && coverType == CourseCoverType.Image
                && x.CoverImageStorageObjectId is not null)
            .WithMessage("A cover image storage object id must be positive.");
    }
}

public sealed record UploadCoverImageResponse(int StorageObjectId);

public static class CourseCoverImageUpload
{
    public const long MaxSizeBytes = 5 * 1024 * 1024;

    public static readonly IReadOnlyDictionary<string, string> AllowedContentTypes = new Dictionary<string, string>
    {
        ["image/png"] = ".png",
        ["image/jpeg"] = ".jpg",
        ["image/webp"] = ".webp",
    };
}

public static class ScormPackageUpload
{
    public const long MaxSizeBytes = ScormPackageLimits.MaxPackageBytes;
}

public sealed record AddChapterRequest(string Title);

public sealed class AddChapterRequestValidator : AbstractValidator<AddChapterRequest>
{
    public AddChapterRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}

public sealed record RenameChapterRequest(string Title);

public sealed class RenameChapterRequestValidator : AbstractValidator<RenameChapterRequest>
{
    public RenameChapterRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}

public sealed record MoveRequest(string Direction);

public sealed class MoveRequestValidator : AbstractValidator<MoveRequest>
{
    public MoveRequestValidator()
    {
        RuleFor(x => x.Direction).Must(d => d is "Up" or "Down")
            .WithMessage("Direction must be 'Up' or 'Down'.");
    }
}

public sealed record AddLessonRequest(string Title, string? Content, bool IncludeInPreview);

public sealed class AddLessonRequestValidator : AbstractValidator<AddLessonRequest>
{
    public AddLessonRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}

public sealed record UpdateLessonRequest(string Title, string? Content, bool IncludeInPreview);

public sealed class UpdateLessonRequestValidator : AbstractValidator<UpdateLessonRequest>
{
    public UpdateLessonRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}

public sealed record QuizOptionRequest(string Text, bool IsCorrect, int SortOrder);

public sealed record QuizQuestionRequest(string Text, string QuestionType, int SortOrder, IReadOnlyList<QuizOptionRequest> Options);

public sealed record LessonPartFileRequest(string FileName, int StorageObjectId);

public sealed record LessonCardRequest(string Title, string Description);

public sealed record LessonTabRequest(string Title, string Text);

public sealed record LessonPartRequest(
    string PartType,
    string? Html,
    int? StorageObjectId,
    IReadOnlyList<QuizQuestionRequest>? QuizQuestions = null,
    int? QuizPassThresholdPercent = null,
    IReadOnlyList<LessonPartFileRequest>? Files = null,
    IReadOnlyList<LessonCardRequest>? Cards = null,
    IReadOnlyList<LessonTabRequest>? Tabs = null);

public sealed record ReplaceLessonPartsRequest(IReadOnlyList<LessonPartRequest> Parts);

public sealed class ReplaceLessonPartsRequestValidator : AbstractValidator<ReplaceLessonPartsRequest>
{
    public ReplaceLessonPartsRequestValidator()
    {
        RuleForEach(x => x.Parts).ChildRules(part =>
        {
            part.RuleFor(p => p.PartType).Must(t => Enum.TryParse<LessonPartType>(t, ignoreCase: true, out _))
                .WithMessage("Part type must be one of Text, Image, Video, Audio, Quiz, Files, Cards, Tabs.");

            part.RuleFor(p => p.Html).NotEmpty()
                .When(p => IsPartType(p.PartType, LessonPartType.Text))
                .WithMessage("Text parts require non-empty content.");

            part.RuleFor(p => p.StorageObjectId).GreaterThan(0)
                .When(p => IsPartType(p.PartType, LessonPartType.Video) || IsPartType(p.PartType, LessonPartType.Audio))
                .WithMessage("Media parts require a storage object id.");

            // Image parts carry a row of images in Files; a lone StorageObjectId is the legacy single-image shape.
            part.RuleFor(p => p.Files).Must((p, files) => p.StorageObjectId > 0 || files is { Count: > 0 })
                .When(p => IsPartType(p.PartType, LessonPartType.Image))
                .WithMessage("Image parts require at least one image.");

            part.RuleFor(p => p.Files).Must(f => f is { Count: > 0 })
                .When(p => IsPartType(p.PartType, LessonPartType.Files))
                .WithMessage("Files parts require at least one file.");

            part.RuleFor(p => p.QuizQuestions).NotEmpty()
                .When(p => IsPartType(p.PartType, LessonPartType.Quiz))
                .WithMessage("Quiz parts require at least one question.");

            part.RuleForEach(p => p.QuizQuestions).ChildRules(question =>
            {
                question.RuleFor(q => q.Text).NotEmpty().WithMessage("Quiz question text cannot be empty.");

                question.RuleFor(q => q.QuestionType).Must(t => Enum.TryParse<QuestionType>(t, ignoreCase: true, out _))
                    .WithMessage("Question type must be SingleChoice or MultipleChoice.");

                question.RuleFor(q => q.Options).Must(o => o.Count >= 2)
                    .WithMessage("Each quiz question requires at least two options.");

                question.RuleFor(q => q).Must(HaveValidCorrectOptionCount)
                    .WithMessage("Single-choice questions require exactly one correct option; multiple-choice questions require at least one.");
            }).When(p => IsPartType(p.PartType, LessonPartType.Quiz));

            part.RuleFor(p => p.QuizPassThresholdPercent).InclusiveBetween(1, 100)
                .When(p => IsPartType(p.PartType, LessonPartType.Quiz) && p.QuizPassThresholdPercent is not null)
                .WithMessage("Quiz pass threshold must be between 1 and 100.");

            part.RuleFor(p => p.Cards).Must(c => c is { Count: >= 1 and <= LessonPart.MaxCardsPerPart })
                .When(p => IsPartType(p.PartType, LessonPartType.Cards))
                .WithMessage($"Card parts require between 1 and {LessonPart.MaxCardsPerPart} cards.");

            part.RuleForEach(p => p.Cards).NotNull();

            part.RuleForEach(p => p.Cards).ChildRules(card =>
            {
                card.RuleFor(c => c.Title).NotEmpty().MaximumLength(LessonCard.MaxTitleLength)
                    .WithMessage($"Card title is required and cannot exceed {LessonCard.MaxTitleLength} characters.");

                card.RuleFor(c => c.Description).NotEmpty().MaximumLength(LessonCard.MaxDescriptionLength)
                    .WithMessage($"Card description is required and cannot exceed {LessonCard.MaxDescriptionLength} characters.");
            }).When(p => IsPartType(p.PartType, LessonPartType.Cards) && p.Cards is not null && p.Cards.All(c => c is not null));

            part.RuleFor(p => p.Tabs).Must(t => t is { Count: >= LessonPart.MinTabsPerPart and <= LessonPart.MaxTabsPerPart })
                .When(p => IsPartType(p.PartType, LessonPartType.Tabs))
                .WithMessage($"Tab parts require between {LessonPart.MinTabsPerPart} and {LessonPart.MaxTabsPerPart} tabs.");

            part.RuleForEach(p => p.Tabs).NotNull();

            part.RuleForEach(p => p.Tabs).ChildRules(tab =>
            {
                tab.RuleFor(t => t.Title).NotEmpty().MaximumLength(LessonTab.MaxTitleLength)
                    .WithMessage($"Tab title is required and cannot exceed {LessonTab.MaxTitleLength} characters.");

                tab.RuleFor(t => t.Text).NotEmpty().MaximumLength(LessonTab.MaxTextLength)
                    .WithMessage($"Tab text is required and cannot exceed {LessonTab.MaxTextLength} characters.");
            }).When(p => IsPartType(p.PartType, LessonPartType.Tabs) && p.Tabs is not null && p.Tabs.All(t => t is not null));
        });
    }

    private static bool IsPartType(string partType, LessonPartType expected) =>
        Enum.TryParse<LessonPartType>(partType, ignoreCase: true, out var parsed) && parsed == expected;

    private static bool HaveValidCorrectOptionCount(QuizQuestionRequest question)
    {
        if (!Enum.TryParse<QuestionType>(question.QuestionType, ignoreCase: true, out var questionType))
            return true; // caught separately by the QuestionType rule above

        var correctCount = question.Options.Count(o => o.IsCorrect);
        return questionType == QuestionType.SingleChoice ? correctCount == 1 : correctCount >= 1;
    }
}

public static class LessonMediaUpload
{
    public static readonly IReadOnlyDictionary<string, (StorageObjectType ObjectType, long MaxSizeBytes)> AllowedContentTypes =
        new Dictionary<string, (StorageObjectType, long)>
        {
            ["image/png"] = (StorageObjectType.Image, 5 * 1024 * 1024),
            ["image/jpeg"] = (StorageObjectType.Image, 5 * 1024 * 1024),
            ["image/webp"] = (StorageObjectType.Image, 5 * 1024 * 1024),
            ["image/gif"] = (StorageObjectType.Image, 5 * 1024 * 1024),
            ["video/mp4"] = (StorageObjectType.Video, 200 * 1024 * 1024),
            ["video/webm"] = (StorageObjectType.Video, 200 * 1024 * 1024),
            ["audio/mpeg"] = (StorageObjectType.Audio, 50 * 1024 * 1024),
            ["audio/wav"] = (StorageObjectType.Audio, 50 * 1024 * 1024),
            ["audio/ogg"] = (StorageObjectType.Audio, 50 * 1024 * 1024),
            ["audio/webm"] = (StorageObjectType.Audio, 50 * 1024 * 1024),
        };
}

public sealed record UploadedLessonFileResponse(int StorageObjectId, string FileName, long SizeBytes, string ContentType);

public static class LessonFileUpload
{
    public const long MaxSizeBytes = 25 * 1024 * 1024;
}

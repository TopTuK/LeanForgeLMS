using FluentValidation;

namespace LF.WebApi.Endpoints;

public sealed record CourseCatalogItemResponse(
    int Id,
    string Title,
    string ShortIntroduction,
    int CategoryId,
    string CategoryName,
    int LessonCount,
    string CoverType,
    string? CoverColor,
    string? CoverImageUrl,
    string PricingType,
    decimal? Price,
    string EnrollmentMode);

public sealed record PagedCourseCatalogResponse(IReadOnlyList<CourseCatalogItemResponse> Items, int TotalCount, int Page, int PageSize);

public sealed record EnrollRequest(int CourseId, string? PromoCode = null);

public sealed class EnrollRequestValidator : AbstractValidator<EnrollRequest>
{
    public EnrollRequestValidator()
    {
        RuleFor(x => x.CourseId).GreaterThan(0);
        RuleFor(x => x.PromoCode).MaximumLength(64).When(x => !string.IsNullOrEmpty(x.PromoCode));
    }
}

public sealed record PromoCodeValidationResponse(
    bool IsValid,
    string? Reason,
    decimal OriginalPrice,
    decimal DiscountedPrice,
    decimal DiscountAmount);

public sealed record EnrollmentSummaryResponse(
    int Id,
    int CourseId,
    string CourseTitle,
    string CourseShortIntroduction,
    string CategoryName,
    int TotalLessonCount,
    int CompletedLessonCount,
    int ProgressPercent,
    DateTime EnrolledAt,
    DateTime? CompletedAt,
    string CoverType,
    string? CoverColor,
    string? CoverImageUrl,
    string Status,
    decimal PricePaid,
    bool IsCourseUnavailable);

public sealed record EnrollmentLessonResponse(int Id, string Title, string Content, int SortOrder, bool IsCompleted, IReadOnlyList<LessonPartResponse> Parts);

public sealed record EnrollmentChapterResponse(int Id, string Title, int SortOrder, IReadOnlyList<EnrollmentLessonResponse> Lessons);

public sealed record EnrollmentDetailResponse(
    int Id,
    int CourseId,
    string CourseTitle,
    string CourseDescription,
    DateTime EnrolledAt,
    DateTime? CompletedAt,
    IReadOnlyList<EnrollmentChapterResponse> Chapters,
    string Status,
    decimal PricePaid,
    bool IsCourseUnavailable,
    bool IsScormCourse,
    string? ScormLaunchUrl);

public sealed record QuizAnswerRequest(int QuestionId, IReadOnlyList<int> SelectedOptionIds);

public sealed record SubmitQuizAttemptRequest(IReadOnlyList<QuizAnswerRequest> Answers);

public sealed class SubmitQuizAttemptRequestValidator : AbstractValidator<SubmitQuizAttemptRequest>
{
    public SubmitQuizAttemptRequestValidator()
    {
        RuleFor(x => x.Answers).NotEmpty().WithMessage("At least one answer is required.");

        RuleForEach(x => x.Answers).ChildRules(answer =>
        {
            answer.RuleFor(a => a.QuestionId).GreaterThan(0);
            answer.RuleFor(a => a.SelectedOptionIds).NotEmpty().WithMessage("Each answer requires at least one selected option.");
        });
    }
}

public sealed record QuizQuestionResultResponse(int QuestionId, bool IsCorrect, IReadOnlyList<int> CorrectOptionIds);

public sealed record QuizAttemptResultResponse(int ScorePercent, bool Passed, IReadOnlyList<QuizQuestionResultResponse> Questions);

public sealed record QuizSubmissionResponse(QuizAttemptResultResponse Result, EnrollmentDetailResponse Enrollment);

public sealed record CoursePreviewLessonResponse(
    int Id,
    string Title,
    int SortOrder,
    bool IncludeInPreview,
    string? Content,
    IReadOnlyList<LessonPartResponse> Parts);

public sealed record CoursePreviewChapterResponse(int Id, string Title, int SortOrder, IReadOnlyList<CoursePreviewLessonResponse> Lessons);

public sealed record CoursePreviewResponse(
    int Id,
    string Title,
    string ShortIntroduction,
    string Description,
    int CategoryId,
    string CategoryName,
    int LessonCount,
    string CoverType,
    string? CoverColor,
    string? CoverImageUrl,
    bool IsEnrolled,
    int? EnrollmentId,
    IReadOnlyList<CoursePreviewChapterResponse> Chapters,
    string PricingType,
    decimal? Price,
    string? EnrollmentStatus,
    string EnrollmentMode,
    bool IsScormCourse,
    string? ScormLaunchUrl);

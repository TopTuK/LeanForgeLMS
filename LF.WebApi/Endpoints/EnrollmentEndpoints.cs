using System.Security.Claims;
using LF.Application.Common.Exceptions;
using LF.Application.Common.Interfaces;
using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Enrollment;
using LF.Application.Services.CourseExport;
using LF.Application.Services.EnrollmentLearning;
using LF.AppDomain.Models.Course.Enums;
using LF.AppDomain.Models.User.Enums;
using LF.WebApi.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;

namespace LF.WebApi.Endpoints;

public sealed class EnrollmentEndpoints : IEndpointGroup
{
    private const int DefaultPageSize = 20;

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/enrollments").WithTags("Enrollments").RequireAuthorization();

        group.MapGet("/catalog", async Task<Results<Ok<PagedCourseCatalogResponse>, UnauthorizedHttpResult>>
            (int? page, int? pageSize, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var effectivePage = page is > 0 ? page.Value : 1;
            var effectivePageSize = pageSize is > 0 ? pageSize.Value : DefaultPageSize;

            var result = await enrollmentService.BrowseCatalogAsync(effectivePage, effectivePageSize, userId.Value);
            return TypedResults.Ok(new PagedCourseCatalogResponse([.. result.Items.Select(ToCatalogItemResponse)], result.TotalCount, effectivePage, effectivePageSize));
        });

        group.MapGet("/catalog/{courseId:int}", async Task<Results<Ok<CoursePreviewResponse>, UnauthorizedHttpResult, NotFound>>
            (int courseId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var preview = await enrollmentService.GetCoursePreviewAsync(courseId, userId.Value);
            return preview is null ? TypedResults.NotFound() : TypedResults.Ok(ToCoursePreviewResponse(preview));
        });

        group.MapGet("/catalog/{courseId:int}/lessons/{lessonId:int}/parts/{partId:int}/media", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound>>
            (int courseId, int lessonId, int partId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService,
             [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var preview = await enrollmentService.GetCoursePreviewAsync(courseId, userId.Value);
            var part = preview?.Chapters.SelectMany(ch => ch.Lessons).FirstOrDefault(l => l.Id == lessonId)?.Parts.FirstOrDefault(p => p.Id == partId);
            if (part?.StorageObjectKey is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(part.StorageObjectKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.Stream(download.Content, download.ContentType);
        });

        group.MapGet("/catalog/{courseId:int}/lessons/{lessonId:int}/parts/{partId:int}/files/{fileId:int}/media", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound>>
            (int courseId, int lessonId, int partId, int fileId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService,
             [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var preview = await enrollmentService.GetCoursePreviewAsync(courseId, userId.Value);
            var file = preview?.Chapters.SelectMany(ch => ch.Lessons).FirstOrDefault(l => l.Id == lessonId)
                ?.Parts.FirstOrDefault(p => p.Id == partId)?.Files.FirstOrDefault(f => f.Id == fileId);
            if (file is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(file.StorageObjectKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.File(download.Content, download.ContentType, fileDownloadName: file.FileName);
        });

        group.MapPost("/", async Task<Results<Created<EnrollmentDetailResponse>, UnauthorizedHttpResult, ValidationProblem, Conflict<string>, ForbidHttpResult>>
            (EnrollRequest request, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new EnrollRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            try
            {
                var enrollment = await enrollmentService.EnrollAsync(request.CourseId, userId.Value, request.PromoCode);
                return TypedResults.Created($"/api/enrollments/{enrollment.Id}", ToDetailResponse(enrollment));
            }
            catch (SelfEnrollmentException)
            {
                return TypedResults.Forbid();
            }
            catch (EnrollmentModeException)
            {
                return TypedResults.Forbid();
            }
            catch (InvalidOperationException ex)
            {
                return TypedResults.Conflict(ex.Message);
            }
        });

        group.MapGet("/promo-codes/validate", async Task<Results<Ok<PromoCodeValidationResponse>, UnauthorizedHttpResult, ValidationProblem>>
            (string? code, int? courseId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            if (string.IsNullOrWhiteSpace(code) || courseId is not > 0)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["code"] = ["A promo code and a valid course id are required."],
                });
            }

            var result = await enrollmentService.ValidatePromoCodeAsync(code, courseId.Value, userId.Value);
            return TypedResults.Ok(new PromoCodeValidationResponse(
                result.IsValid, result.Reason, result.OriginalPrice, result.DiscountedPrice, result.DiscountAmount));
        });

        group.MapGet("/mine", async Task<Results<Ok<IReadOnlyList<EnrollmentSummaryResponse>>, UnauthorizedHttpResult>>
            (string? status, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var statusFilter = Enum.TryParse<EnrollmentStatusFilter>(status, ignoreCase: true, out var parsed)
                ? parsed
                : EnrollmentStatusFilter.Active;

            var result = await enrollmentService.ListMyEnrollmentsAsync(userId.Value, statusFilter);
            return TypedResults.Ok<IReadOnlyList<EnrollmentSummaryResponse>>([.. result.Select(ToSummaryResponse)]);
        });

        group.MapGet("/{id:int}", async Task<Results<Ok<EnrollmentDetailResponse>, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var enrollment = await enrollmentService.GetEnrollmentAsync(id, userId.Value, isAdmin);
                return enrollment is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(enrollment));
            }
            catch (EnrollmentAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapGet("/{id:int}/export/pdf", async Task<Results<FileContentHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult, Conflict<string>>>
            (int id, string? lang, ClaimsPrincipal user, ICourseExportService courseExportService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var file = await courseExportService.ExportEnrollmentPdfAsync(id, userId.Value, isAdmin, lang, ct);
                return file is null ? TypedResults.NotFound() : TypedResults.File(file.Content, "application/pdf", file.FileName);
            }
            catch (EnrollmentAuthorizationException)
            {
                return TypedResults.Forbid();
            }
            catch (CourseUnavailableException ex)
            {
                return TypedResults.Conflict(ex.Message);
            }
        });

        group.MapPost("/{id:int}/lessons/{lessonId:int}/complete", async Task<Results<Ok<EnrollmentDetailResponse>, UnauthorizedHttpResult, NotFound, ForbidHttpResult, Conflict<string>>>
            (int id, int lessonId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var enrollment = await enrollmentService.CompleteLessonAsync(id, lessonId, userId.Value, isAdmin);
                return enrollment is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(enrollment));
            }
            catch (EnrollmentAuthorizationException)
            {
                return TypedResults.Forbid();
            }
            catch (InvalidOperationException ex)
            {
                return TypedResults.Conflict(ex.Message);
            }
        });

        group.MapPost("/{id:int}/lessons/{lessonId:int}/parts/{partId:int}/quiz/submit", async Task<Results<Ok<QuizSubmissionResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult, Conflict<string>>>
            (int id, int lessonId, int partId, SubmitQuizAttemptRequest request, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new SubmitQuizAttemptRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var answers = request.Answers.Select(a => new QuizAnswerInputDto { QuestionId = a.QuestionId, SelectedOptionIds = a.SelectedOptionIds }).ToList();

            try
            {
                var submission = await enrollmentService.SubmitQuizAttemptAsync(id, lessonId, partId, answers, userId.Value, isAdmin);
                return submission is null ? TypedResults.NotFound() : TypedResults.Ok(ToQuizSubmissionResponse(submission));
            }
            catch (EnrollmentAuthorizationException)
            {
                return TypedResults.Forbid();
            }
            catch (InvalidOperationException ex)
            {
                return TypedResults.Conflict(ex.Message);
            }
        });

        group.MapGet("/{id:int}/lessons/{lessonId:int}/parts/{partId:int}/media", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, int lessonId, int partId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService,
             [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            EnrollmentDetailDto? enrollment;
            try
            {
                enrollment = await enrollmentService.GetEnrollmentAsync(id, userId.Value, isAdmin);
            }
            catch (EnrollmentAuthorizationException)
            {
                return TypedResults.Forbid();
            }

            var part = enrollment?.Chapters.SelectMany(ch => ch.Lessons).FirstOrDefault(l => l.Id == lessonId)?.Parts.FirstOrDefault(p => p.Id == partId);
            if (part?.StorageObjectKey is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(part.StorageObjectKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.Stream(download.Content, download.ContentType);
        });

        group.MapGet("/{id:int}/lessons/{lessonId:int}/parts/{partId:int}/files/{fileId:int}/media", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, int lessonId, int partId, int fileId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService,
             [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            EnrollmentDetailDto? enrollment;
            try
            {
                enrollment = await enrollmentService.GetEnrollmentAsync(id, userId.Value, isAdmin);
            }
            catch (EnrollmentAuthorizationException)
            {
                return TypedResults.Forbid();
            }

            var file = enrollment?.Chapters.SelectMany(ch => ch.Lessons).FirstOrDefault(l => l.Id == lessonId)
                ?.Parts.FirstOrDefault(p => p.Id == partId)?.Files.FirstOrDefault(f => f.Id == fileId);
            if (file is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(file.StorageObjectKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.File(download.Content, download.ContentType, fileDownloadName: file.FileName);
        });

        group.MapGet("/courses/{courseId:int}/cover/image", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound>>
            (int courseId, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService, [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var cover = await enrollmentService.GetCourseCoverAsync(courseId, userId.Value);
            if (cover is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(cover.CoverImageKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.Stream(download.Content, download.ContentType);
        });
    }

    private static CourseCatalogItemResponse ToCatalogItemResponse(CourseCatalogItemDto item) => new(
        item.Id,
        item.Title,
        item.ShortIntroduction,
        item.CategoryId,
        item.CategoryName,
        item.LessonCount,
        item.CoverType.ToString(),
        item.CoverColor?.ToString(),
        item.CoverType == CourseCoverType.Image ? $"/api/enrollments/courses/{item.Id}/cover/image" : null,
        item.PricingType.ToString(),
        item.Price,
        item.EnrollmentMode.ToString());

    private static EnrollmentSummaryResponse ToSummaryResponse(EnrollmentSummaryDto dto) => new(
        dto.Id,
        dto.CourseId,
        dto.CourseTitle,
        dto.CourseShortIntroduction,
        dto.CategoryName,
        dto.TotalLessonCount,
        dto.CompletedLessonCount,
        dto.ProgressPercent,
        dto.EnrolledAt,
        dto.CompletedAt,
        dto.CoverType.ToString(),
        dto.CoverColor?.ToString(),
        dto.CoverType == CourseCoverType.Image ? $"/api/enrollments/courses/{dto.CourseId}/cover/image" : null,
        dto.Status.ToString(),
        dto.PricePaid,
        dto.IsCourseUnavailable);

    private static QuizSubmissionResponse ToQuizSubmissionResponse(QuizSubmissionDto dto) => new(
        new QuizAttemptResultResponse(
            dto.Result.ScorePercent,
            dto.Result.Passed,
            [.. dto.Result.Questions.Select(q => new QuizQuestionResultResponse(q.QuestionId, q.IsCorrect, q.CorrectOptionIds))]),
        ToDetailResponse(dto.Enrollment));

    private static EnrollmentDetailResponse ToDetailResponse(EnrollmentDetailDto dto) => new(
        dto.Id,
        dto.CourseId,
        dto.CourseTitle,
        dto.CourseDescription,
        dto.EnrolledAt,
        dto.CompletedAt,
        [.. dto.Chapters.Select(ch => ToChapterResponse(dto.Id, ch))],
        dto.Status.ToString(),
        dto.PricePaid,
        dto.IsCourseUnavailable,
        dto.IsScormCourse,
        dto.IsScormCourse ? $"/api/enrollments/{dto.Id}/scorm/files/{dto.ScormLaunchPath}" : null);

    private static EnrollmentChapterResponse ToChapterResponse(int enrollmentId, EnrollmentChapterDto chapter) => new(
        chapter.Id,
        chapter.Title,
        chapter.SortOrder,
        [.. chapter.Lessons.Select(l => ToLessonResponse(enrollmentId, l))]);

    private static EnrollmentLessonResponse ToLessonResponse(int enrollmentId, EnrollmentLessonDto lesson) => new(
        lesson.Id,
        lesson.Title,
        lesson.Content,
        lesson.SortOrder,
        lesson.IsCompleted,
        [.. lesson.Parts.Select(p => ToLessonPartResponse(enrollmentId, lesson.Id, p))]);

    // Correct answers must never reach a learner before they submit — IsCorrect/CorrectOptionIds are
    // deliberately nulled out here even though the underlying LessonPartDto carries the real values
    // (the authoring-side mapping in CourseEndpoints keeps them, since that path is owner/admin only).
    private static LessonPartResponse ToLessonPartResponse(int enrollmentId, int lessonId, LessonPartDto part) => new(
        part.Id,
        part.PartType.ToString(),
        part.SortOrder,
        part.Html,
        part.StorageObjectId,
        part.StorageObjectKey is null
            ? null
            : $"/api/enrollments/{enrollmentId}/lessons/{lessonId}/parts/{part.Id}/media",
        part.PartType == LessonPartType.Quiz ? [.. part.QuizQuestions.Select(ToLearnerQuizQuestionResponse)] : null,
        part.PartType == LessonPartType.Quiz ? part.QuizPassThresholdPercent : null,
        part.PartType is LessonPartType.Files or LessonPartType.Image ? [.. part.Files.Select(f => ToLessonPartFileResponse(enrollmentId, lessonId, part.Id, f))] : null,
        part.PartType == LessonPartType.Cards ? [.. part.Cards.OrderBy(c => c.SortOrder).Select(ToLessonCardResponse)] : null,
        part.PartType == LessonPartType.Tabs ? [.. part.Tabs.OrderBy(t => t.SortOrder).Select(ToLessonTabResponse)] : null);

    private static LessonCardResponse ToLessonCardResponse(LessonCardDto card) => new(
        card.Id, card.Title, card.Description, card.SortOrder);

    private static LessonTabResponse ToLessonTabResponse(LessonTabDto tab) => new(
        tab.Id, tab.Title, tab.Text, tab.SortOrder);

    private static LessonPartFileResponse ToLessonPartFileResponse(int enrollmentId, int lessonId, int partId, LessonPartFileDto file) => new(
        file.Id,
        file.FileName,
        file.StorageObjectId,
        file.StorageObjectSizeBytes,
        file.StorageObjectContentType,
        $"/api/enrollments/{enrollmentId}/lessons/{lessonId}/parts/{partId}/files/{file.Id}/media");

    private static CoursePreviewResponse ToCoursePreviewResponse(CoursePreviewDto dto) => new(
        dto.Id,
        dto.Title,
        dto.ShortIntroduction,
        dto.Description,
        dto.CategoryId,
        dto.CategoryName,
        dto.LessonCount,
        dto.CoverType.ToString(),
        dto.CoverColor?.ToString(),
        dto.CoverType == CourseCoverType.Image ? $"/api/enrollments/courses/{dto.Id}/cover/image" : null,
        dto.IsEnrolled,
        dto.EnrollmentId,
        [.. dto.Chapters.Select(ch => ToCoursePreviewChapterResponse(dto.Id, ch))],
        dto.PricingType.ToString(),
        dto.Price,
        dto.EnrollmentStatus?.ToString(),
        dto.EnrollmentMode.ToString(),
        dto.IsScormCourse,
        dto.EnrollmentId is { } enrollmentId && dto.IsScormCourse ? $"/api/enrollments/{enrollmentId}/scorm/files/{dto.ScormLaunchPath}" : null);

    private static CoursePreviewChapterResponse ToCoursePreviewChapterResponse(int courseId, CoursePreviewChapterDto chapter) => new(
        chapter.Id,
        chapter.Title,
        chapter.SortOrder,
        [.. chapter.Lessons.Select(l => ToCoursePreviewLessonResponse(courseId, l))]);

    private static CoursePreviewLessonResponse ToCoursePreviewLessonResponse(int courseId, CoursePreviewLessonDto lesson) => new(
        lesson.Id,
        lesson.Title,
        lesson.SortOrder,
        lesson.IncludeInPreview,
        lesson.Content,
        [.. lesson.Parts.Select(p => ToPreviewLessonPartResponse(courseId, lesson.Id, p))]);

    // Preview lessons are the only content a not-yet-enrolled student can reach, so quiz parts
    // are stripped to a bare marker here (empty QuizQuestions) rather than reusing the
    // enrolled-learner masking in ToLessonPartResponse, which still sends question/option text.
    private static LessonPartResponse ToPreviewLessonPartResponse(int courseId, int lessonId, LessonPartDto part) => new(
        part.Id,
        part.PartType.ToString(),
        part.SortOrder,
        part.Html,
        part.StorageObjectId,
        part.StorageObjectKey is null
            ? null
            : $"/api/enrollments/catalog/{courseId}/lessons/{lessonId}/parts/{part.Id}/media",
        part.PartType == LessonPartType.Quiz ? [] : null,
        part.PartType == LessonPartType.Quiz ? part.QuizPassThresholdPercent : null,
        part.PartType is LessonPartType.Files or LessonPartType.Image ? [.. part.Files.Select(f => ToCoursePreviewLessonPartFileResponse(courseId, lessonId, part.Id, f))] : null,
        part.PartType == LessonPartType.Cards ? [.. part.Cards.OrderBy(c => c.SortOrder).Select(ToLessonCardResponse)] : null,
        part.PartType == LessonPartType.Tabs ? [.. part.Tabs.OrderBy(t => t.SortOrder).Select(ToLessonTabResponse)] : null);

    private static LessonPartFileResponse ToCoursePreviewLessonPartFileResponse(int courseId, int lessonId, int partId, LessonPartFileDto file) => new(
        file.Id,
        file.FileName,
        file.StorageObjectId,
        file.StorageObjectSizeBytes,
        file.StorageObjectContentType,
        $"/api/enrollments/catalog/{courseId}/lessons/{lessonId}/parts/{partId}/files/{file.Id}/media");

    private static QuizQuestionResponse ToLearnerQuizQuestionResponse(QuizQuestionDto question) => new(
        question.Id,
        question.Text,
        question.QuestionType.ToString(),
        question.SortOrder,
        [.. question.Options.Select(o => new QuizOptionResponse(o.Id, o.Text, null, o.SortOrder))]);
}

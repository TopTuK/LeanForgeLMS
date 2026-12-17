using System.Security.Claims;
using LF.AppDomain.Models.Course.Enums;
using LF.AppDomain.Models.Storage.Enums;
using LF.AppDomain.Models.User.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.Common.Interfaces;
using LF.Application.ModelDto.Course;
using LF.Application.Services.CourseAuthoring;
using LF.Application.Services.Scorm;
using LF.Application.Services.Storage;
using LF.WebApi.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace LF.WebApi.Endpoints;

public sealed class CourseEndpoints : IEndpointGroup
{
    private const int DefaultPageSize = 20;

    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/courses").WithTags("Courses").RequireAuthorization("CourseCreatorOrAdmin");

        group.MapGet("/categories", async Task<Results<Ok<IReadOnlyList<CategoryResponse>>, UnauthorizedHttpResult>>
            (ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            if (user.GetUserId() is null) return TypedResults.Unauthorized();

            var categories = await courseService.ListCategoriesAsync();
            return TypedResults.Ok<IReadOnlyList<CategoryResponse>>([.. categories.Select(c => new CategoryResponse(c.Id, c.Name, c.IsDefault))]);
        });

        group.MapGet("/", async Task<Results<Ok<PagedCoursesResponse>, UnauthorizedHttpResult>>
            (int? page, int? pageSize, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var effectivePage = page is > 0 ? page.Value : 1;
            var effectivePageSize = pageSize is > 0 ? pageSize.Value : DefaultPageSize;
            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            var result = await courseService.ListCoursesAsync(effectivePage, effectivePageSize, userId.Value, isAdmin);
            return TypedResults.Ok(new PagedCoursesResponse([.. result.Items.Select(ToSummaryResponse)], result.TotalCount, effectivePage, effectivePageSize));
        });

        group.MapPost("/", async Task<Results<Created<CourseDetailResponse>, UnauthorizedHttpResult, ValidationProblem>>
            (CreateCourseRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new CreateCourseRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var coverType = Enum.Parse<CourseCoverType>(request.CoverType, ignoreCase: true);
            var pricingType = Enum.Parse<CoursePricingType>(request.PricingType, ignoreCase: true);
            var dto = new CreateCourseDto
            {
                Title = request.Title,
                ShortIntroduction = request.ShortIntroduction,
                Description = request.Description,
                CategoryId = request.CategoryId,
                CoverType = coverType,
                CoverColor = coverType == CourseCoverType.Color ? Enum.Parse<CourseCoverColor>(request.CoverColor!, ignoreCase: true) : null,
                CoverImageStorageObjectId = coverType == CourseCoverType.Image ? request.CoverImageStorageObjectId : null,
                PricingType = pricingType,
                Price = pricingType == CoursePricingType.Paid ? request.Price : null,
                EnrollmentMode = Enum.Parse<CourseEnrollmentMode>(request.EnrollmentMode, ignoreCase: true),
            };

            try
            {
                var course = await courseService.CreateCourseAsync(dto, userId.Value);
                return TypedResults.Created($"/api/courses/{course.Id}", ToDetailResponse(course));
            }
            catch (ArgumentException)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["categoryId"] = ["Category or cover image not found."],
                });
            }
        });

        group.MapPost("/import", async Task<Results<Created<CourseDetailResponse>, UnauthorizedHttpResult, ValidationProblem>>
            ([FromForm] ImportCourseForm form, ClaimsPrincipal user, IScormCourseImportService importService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var request = form.ToRequest();
            var validation = new CreateCourseRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var file = form.File;
            if (file is null || file.Length == 0 || file.Length > ScormPackageUpload.MaxSizeBytes || !IsZipFile(file))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["Upload a SCORM .zip package no larger than 25 MB."],
                });
            }

            var coverType = Enum.Parse<CourseCoverType>(request.CoverType, ignoreCase: true);
            var pricingType = Enum.Parse<CoursePricingType>(request.PricingType, ignoreCase: true);
            var details = new CreateCourseDto
            {
                Title = request.Title,
                ShortIntroduction = request.ShortIntroduction,
                Description = request.Description,
                CategoryId = request.CategoryId,
                CoverType = coverType,
                CoverColor = coverType == CourseCoverType.Color ? Enum.Parse<CourseCoverColor>(request.CoverColor!, ignoreCase: true) : null,
                CoverImageStorageObjectId = coverType == CourseCoverType.Image ? request.CoverImageStorageObjectId : null,
                PricingType = pricingType,
                Price = pricingType == CoursePricingType.Paid ? request.Price : null,
                EnrollmentMode = Enum.Parse<CourseEnrollmentMode>(request.EnrollmentMode, ignoreCase: true),
            };

            try
            {
                await using var stream = file.OpenReadStream();
                var course = await importService.ImportAsync(stream, details, userId.Value, ct);
                return TypedResults.Created($"/api/courses/{course.Id}", ToDetailResponse(course));
            }
            catch (InvalidScormPackageException)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["The file is not a SCORM package that can be imported."],
                });
            }
            catch (ArgumentException)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["categoryId"] = ["Category or cover image not found."],
                });
            }
        }).DisableAntiforgery();

        group.MapPost("/cover-image", async Task<Results<Ok<UploadCoverImageResponse>, UnauthorizedHttpResult, ValidationProblem>>
            (IFormFile file, ClaimsPrincipal user, IStorageService storageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            if (file.Length == 0 || file.Length > CourseCoverImageUpload.MaxSizeBytes
                || !CourseCoverImageUpload.AllowedContentTypes.ContainsKey(file.ContentType))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["Cover image must be a PNG, JPEG or WEBP image no larger than 5 MB."],
                });
            }

            await using var stream = file.OpenReadStream();
            var storageObject = await storageService.UploadImageAsync(stream, file.ContentType, file.Length, userId.Value, ct);

            return TypedResults.Ok(new UploadCoverImageResponse(storageObject.Id));
        }).DisableAntiforgery();

        group.MapPost("/lesson-media", async Task<Results<Ok<UploadCoverImageResponse>, UnauthorizedHttpResult, ValidationProblem>>
            (IFormFile file, ClaimsPrincipal user, IStorageService storageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            if (file.Length == 0 || !LessonMediaUpload.AllowedContentTypes.TryGetValue(file.ContentType, out var mediaInfo)
                || file.Length > mediaInfo.MaxSizeBytes)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["file"] = ["File must be a supported image, video or audio type within the size limit for that type."],
                });
            }

            await using var stream = file.OpenReadStream();
            var storageObject = await storageService.UploadMediaAsync(mediaInfo.ObjectType, stream, file.ContentType, file.Length, userId.Value, ct);

            return TypedResults.Ok(new UploadCoverImageResponse(storageObject.Id));
        }).DisableAntiforgery();

        group.MapPost("/lesson-files", async Task<Results<Ok<IReadOnlyList<UploadedLessonFileResponse>>, UnauthorizedHttpResult, ValidationProblem>>
            (IFormFileCollection files, ClaimsPrincipal user, IStorageService storageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            if (files.Count == 0 || files.Any(f => f.Length == 0 || f.Length > LessonFileUpload.MaxSizeBytes))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["files"] = [$"Each file must be non-empty and at most {LessonFileUpload.MaxSizeBytes / (1024 * 1024)}MB."],
                });
            }

            var uploaded = new List<UploadedLessonFileResponse>(files.Count);
            foreach (var file in files)
            {
                await using var stream = file.OpenReadStream();
                var storageObject = await storageService.UploadMediaAsync(StorageObjectType.File, stream, file.ContentType, file.Length, userId.Value, ct);
                uploaded.Add(new UploadedLessonFileResponse(storageObject.Id, file.FileName, file.Length, file.ContentType));
            }

            return TypedResults.Ok<IReadOnlyList<UploadedLessonFileResponse>>(uploaded);
        }).DisableAntiforgery();

        group.MapGet("/{id:int}/cover/image", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, ClaimsPrincipal user, ICourseAuthoringService courseService, [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            CourseDetailDto? course;
            try
            {
                course = await courseService.GetCourseAsync(id, userId.Value, isAdmin);
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }

            if (course is null || course.CoverImageKey is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(course.CoverImageKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.Stream(download.Content, download.ContentType);
        });

        group.MapGet("/{id:int}", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var course = await courseService.GetCourseAsync(id, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPut("/{id:int}", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult, Conflict<string>>>
            (int id, UpdateCourseRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new UpdateCourseRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var coverType = Enum.Parse<CourseCoverType>(request.CoverType, ignoreCase: true);
            var pricingType = Enum.Parse<CoursePricingType>(request.PricingType, ignoreCase: true);
            var dto = new UpdateCourseDetailsDto
            {
                Title = request.Title,
                ShortIntroduction = request.ShortIntroduction,
                Description = request.Description,
                CategoryId = request.CategoryId,
                CoverType = coverType,
                CoverColor = coverType == CourseCoverType.Color ? Enum.Parse<CourseCoverColor>(request.CoverColor!, ignoreCase: true) : null,
                CoverImageStorageObjectId = coverType == CourseCoverType.Image ? request.CoverImageStorageObjectId : null,
                PricingType = pricingType,
                Price = pricingType == CoursePricingType.Paid ? request.Price : null,
                EnrollmentMode = Enum.Parse<CourseEnrollmentMode>(request.EnrollmentMode, ignoreCase: true),
            };

            try
            {
                var course = await courseService.UpdateCourseDetailsAsync(id, dto, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
            catch (InvalidOperationException ex)
            {
                return TypedResults.Conflict(ex.Message);
            }
            catch (ArgumentException)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["categoryId"] = ["Category or cover image not found."],
                });
            }
        });

        group.MapPost("/{id:int}/chapters", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, AddChapterRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new AddChapterRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var course = await courseService.AddChapterAsync(id, request.Title, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPut("/{id:int}/chapters/{chapterId:int}", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, int chapterId, RenameChapterRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new RenameChapterRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var course = await courseService.RenameChapterAsync(id, chapterId, request.Title, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPost("/{id:int}/chapters/{chapterId:int}/move", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, int chapterId, MoveRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new MoveRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var direction = Enum.Parse<MoveDirection>(request.Direction);

            try
            {
                var course = await courseService.MoveChapterAsync(id, chapterId, direction, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapDelete("/{id:int}/chapters/{chapterId:int}", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, int chapterId, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var course = await courseService.RemoveChapterAsync(id, chapterId, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPost("/{id:int}/chapters/{chapterId:int}/lessons", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, int chapterId, AddLessonRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new AddLessonRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var dto = new AddLessonDto { Title = request.Title, Content = request.Content, IncludeInPreview = request.IncludeInPreview };

            try
            {
                var course = await courseService.AddLessonAsync(id, chapterId, dto, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPut("/{id:int}/chapters/{chapterId:int}/lessons/{lessonId:int}", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, int chapterId, int lessonId, UpdateLessonRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new UpdateLessonRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var dto = new UpdateLessonDto { Title = request.Title, Content = request.Content ?? string.Empty, IncludeInPreview = request.IncludeInPreview };

            try
            {
                var course = await courseService.UpdateLessonAsync(id, chapterId, lessonId, dto, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPut("/{id:int}/chapters/{chapterId:int}/lessons/{lessonId:int}/parts", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, int chapterId, int lessonId, ReplaceLessonPartsRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new ReplaceLessonPartsRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var parts = request.Parts.Select(p => new ReplaceLessonPartInputDto
            {
                PartType = Enum.Parse<LessonPartType>(p.PartType, ignoreCase: true),
                Html = p.Html,
                StorageObjectId = p.StorageObjectId,
                QuizPassThresholdPercent = p.QuizPassThresholdPercent,
                QuizQuestions = p.QuizQuestions?.Select(q => new QuizQuestionInputDto
                {
                    Text = q.Text,
                    QuestionType = Enum.Parse<QuestionType>(q.QuestionType, ignoreCase: true),
                    SortOrder = q.SortOrder,
                    Options = [.. q.Options.Select(o => new QuizOptionInputDto
                    {
                        Text = o.Text,
                        IsCorrect = o.IsCorrect,
                        SortOrder = o.SortOrder,
                    })],
                }).ToList(),
                Files = p.Files?.Select(f => new LessonPartFileInputDto
                {
                    FileName = f.FileName,
                    StorageObjectId = f.StorageObjectId,
                }).ToList(),
                Cards = p.Cards?.Select(c => new LessonCardInputDto
                {
                    Title = c.Title,
                    Description = c.Description,
                }).ToList(),
                Tabs = p.Tabs?.Select(t => new LessonTabInputDto
                {
                    Title = t.Title,
                    Text = t.Text,
                }).ToList(),
            }).ToList();

            try
            {
                var course = await courseService.ReplaceLessonPartsAsync(id, chapterId, lessonId, parts, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
            catch (ArgumentException)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["parts"] = ["One or more referenced media items were not found."],
                });
            }
        });

        group.MapGet("/{id:int}/chapters/{chapterId:int}/lessons/{lessonId:int}/parts/{partId:int}/media", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, int chapterId, int lessonId, int partId, ClaimsPrincipal user, ICourseAuthoringService courseService,
             [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            CourseDetailDto? course;
            try
            {
                course = await courseService.GetCourseAsync(id, userId.Value, isAdmin);
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }

            var part = course?.Chapters.FirstOrDefault(ch => ch.Id == chapterId)?.Lessons.FirstOrDefault(l => l.Id == lessonId)?.Parts.FirstOrDefault(p => p.Id == partId);
            if (part?.StorageObjectKey is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(part.StorageObjectKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.Stream(download.Content, download.ContentType);
        });

        group.MapGet("/{id:int}/chapters/{chapterId:int}/lessons/{lessonId:int}/parts/{partId:int}/files/{fileId:int}/media", async Task<Results<FileStreamHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, int chapterId, int lessonId, int partId, int fileId, ClaimsPrincipal user, ICourseAuthoringService courseService,
             [FromKeyedServices("storage")] IFileStorageService fileStorageService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            CourseDetailDto? course;
            try
            {
                course = await courseService.GetCourseAsync(id, userId.Value, isAdmin);
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }

            var file = course?.Chapters.FirstOrDefault(ch => ch.Id == chapterId)?.Lessons.FirstOrDefault(l => l.Id == lessonId)
                ?.Parts.FirstOrDefault(p => p.Id == partId)?.Files.FirstOrDefault(f => f.Id == fileId);
            if (file is null) return TypedResults.NotFound();

            var download = await fileStorageService.DownloadAsync(file.StorageObjectKey, ct);
            return download is null ? TypedResults.NotFound() : TypedResults.File(download.Content, download.ContentType, fileDownloadName: file.FileName);
        });

        group.MapPost("/{id:int}/chapters/{chapterId:int}/lessons/{lessonId:int}/move", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ValidationProblem, ForbidHttpResult>>
            (int id, int chapterId, int lessonId, MoveRequest request, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var validation = new MoveRequestValidator().Validate(request);
            if (!validation.IsValid) return TypedResults.ValidationProblem(validation.ToDictionary());

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));
            var direction = Enum.Parse<MoveDirection>(request.Direction);

            try
            {
                var course = await courseService.MoveLessonAsync(id, chapterId, lessonId, direction, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapDelete("/{id:int}/chapters/{chapterId:int}/lessons/{lessonId:int}", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, int chapterId, int lessonId, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var course = await courseService.RemoveLessonAsync(id, chapterId, lessonId, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });

        group.MapPost("/{id:int}/publish", async Task<Results<Ok<CourseDetailResponse>, UnauthorizedHttpResult, NotFound, Conflict<string>, ForbidHttpResult>>
            (int id, ClaimsPrincipal user, ICourseAuthoringService courseService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            var isAdmin = user.IsInRole(nameof(UserRole.Admin));

            try
            {
                var course = await courseService.PublishCourseAsync(id, userId.Value, isAdmin);
                return course is null ? TypedResults.NotFound() : TypedResults.Ok(ToDetailResponse(course));
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
            catch (InvalidOperationException ex)
            {
                return TypedResults.Conflict(ex.Message);
            }
        });
    }

    private static bool IsZipFile(IFormFile file)
    {
        if (!string.Equals(Path.GetExtension(file.FileName), ".zip", StringComparison.OrdinalIgnoreCase))
            return false;

        Span<byte> header = stackalloc byte[2];
        using var stream = file.OpenReadStream();
        return stream.Read(header) == 2 && header[0] == (byte)'P' && header[1] == (byte)'K';
    }

    private static CourseDetailResponse ToDetailResponse(CourseDetailDto course) => new(
        course.Id,
        course.Title,
        course.ShortIntroduction,
        course.Description,
        course.CoverType.ToString(),
        course.CoverColor?.ToString(),
        course.CoverType == CourseCoverType.Image ? $"/api/courses/{course.Id}/cover/image" : null,
        course.IsPublished,
        course.IsScormCourse,
        course.IsScormCourse ? $"/api/courses/{course.Id}/scorm/files/{course.ScormLaunchPath}" : null,
        course.CategoryId,
        course.CategoryName,
        course.CreatedByUserId,
        course.CreatedAt,
        [.. course.Chapters.Select(ch => ToChapterResponse(course.Id, ch))],
        course.PricingType.ToString(),
        course.Price,
        course.EnrollmentMode.ToString());

    private static ChapterResponse ToChapterResponse(int courseId, ChapterDto chapter) => new(
        chapter.Id,
        chapter.Title,
        chapter.SortOrder,
        [.. chapter.Lessons.Select(l => ToLessonResponse(courseId, chapter.Id, l))]);

    private static LessonResponse ToLessonResponse(int courseId, int chapterId, LessonDto lesson) => new(
        lesson.Id,
        lesson.Title,
        lesson.Content,
        lesson.IncludeInPreview,
        lesson.SortOrder,
        [.. lesson.Parts.Select(p => ToLessonPartResponse(courseId, chapterId, lesson.Id, p))]);

    private static LessonPartResponse ToLessonPartResponse(int courseId, int chapterId, int lessonId, LessonPartDto part) => new(
        part.Id,
        part.PartType.ToString(),
        part.SortOrder,
        part.Html,
        part.StorageObjectId,
        part.StorageObjectKey is null
            ? null
            : $"/api/courses/{courseId}/chapters/{chapterId}/lessons/{lessonId}/parts/{part.Id}/media",
        part.PartType == LessonPartType.Quiz ? [.. part.QuizQuestions.Select(ToQuizQuestionResponse)] : null,
        part.PartType == LessonPartType.Quiz ? part.QuizPassThresholdPercent : null,
        part.PartType is LessonPartType.Files or LessonPartType.Image ? [.. part.Files.Select(f => ToLessonPartFileResponse(courseId, chapterId, lessonId, part.Id, f))] : null,
        part.PartType == LessonPartType.Cards ? [.. part.Cards.OrderBy(c => c.SortOrder).Select(ToLessonCardResponse)] : null,
        part.PartType == LessonPartType.Tabs ? [.. part.Tabs.OrderBy(t => t.SortOrder).Select(ToLessonTabResponse)] : null);

    private static LessonCardResponse ToLessonCardResponse(LessonCardDto card) => new(
        card.Id, card.Title, card.Description, card.SortOrder);

    private static LessonTabResponse ToLessonTabResponse(LessonTabDto tab) => new(
        tab.Id, tab.Title, tab.Text, tab.SortOrder);

    private static LessonPartFileResponse ToLessonPartFileResponse(int courseId, int chapterId, int lessonId, int partId, LessonPartFileDto file) => new(
        file.Id,
        file.FileName,
        file.StorageObjectId,
        file.StorageObjectSizeBytes,
        file.StorageObjectContentType,
        $"/api/courses/{courseId}/chapters/{chapterId}/lessons/{lessonId}/parts/{partId}/files/{file.Id}/media");

    private static QuizQuestionResponse ToQuizQuestionResponse(QuizQuestionDto question) => new(
        question.Id,
        question.Text,
        question.QuestionType.ToString(),
        question.SortOrder,
        [.. question.Options.Select(o => new QuizOptionResponse(o.Id, o.Text, o.IsCorrect, o.SortOrder))]);

    private static CourseSummaryResponse ToSummaryResponse(CourseSummaryDto course) => new(
        course.Id,
        course.Title,
        course.ShortIntroduction,
        course.CoverType.ToString(),
        course.CoverColor?.ToString(),
        course.CoverType == CourseCoverType.Image ? $"/api/courses/{course.Id}/cover/image" : null,
        course.IsPublished,
        course.CategoryId,
        course.CategoryName,
        course.CreatedByUserId,
        course.CreatedAt,
        course.ChapterCount,
        course.PricingType.ToString(),
        course.Price,
        course.EnrollmentMode.ToString());
}

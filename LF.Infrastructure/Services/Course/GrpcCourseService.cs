using System.Globalization;
using Grpc.Core;
using LF.Application.Common.Exceptions;
using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Enrollment;
using LF.Application.Services.Course;
using LF.CourseService;
using Mapster;
using Microsoft.Extensions.Logging;
using AppEnrollmentStatus = LF.AppDomain.Models.Course.Enums.EnrollmentStatus;
using AppMoveDirection = LF.Application.ModelDto.Course.MoveDirection;
using RpcMoveDirection = LF.CourseService.MoveDirection;

namespace LF.Infrastructure.Services.Course;

internal sealed class GrpcCourseService(ILogger<GrpcCourseService> logger,
    CourseServiceRpc.CourseServiceRpcClient courseServiceRpcClient) : IGrpcCourseService
{
    private readonly ILogger<GrpcCourseService> _logger = logger;
    private readonly CourseServiceRpc.CourseServiceRpcClient _courseServiceRpcClient = courseServiceRpcClient;

    public async Task<CourseDetailDto> CreateCourseAsync(CreateCourseDto dto, int createdByUserId)
    {
        _logger.LogInformation("GrpcCourseService::CreateCourseAsync: called with Title={Title} CreatedByUserId={CreatedByUserId}", dto.Title, createdByUserId);

        var request = dto.Adapt<CreateCourseRequest>();
        request.CreatedByUserId = createdByUserId;

        try
        {
            var reply = await _courseServiceRpcClient.CreateCourseAsync(request);
            return reply.Adapt<CourseDetailDto>();
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
        {
            throw new ArgumentException(ex.Status.Detail);
        }
    }

    public async Task<CourseDetailDto> ImportCourseAsync(ImportCourseDto dto, int createdByUserId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("GrpcCourseService::ImportCourseAsync: called with Title={Title} CreatedByUserId={CreatedByUserId}",
            dto.Title, createdByUserId);

        var request = new ImportCourseRequest
        {
            CategoryId = dto.CategoryId,
            CreatedByUserId = createdByUserId,
            Title = dto.Title,
            ShortIntroduction = dto.ShortIntroduction,
            Description = dto.Description,
            CoverType = (CourseCoverType)(int)dto.CoverType,
            CoverColor = (CourseCoverColor)(dto.CoverColor is { } color ? (int)color : 0),
            CoverImageStorageObjectId = dto.CoverImageStorageObjectId,
            PricingType = (CoursePricingType)(int)dto.PricingType,
            PriceRub = CourseReplyMappingConfig.ToText(dto.Price),
            EnrollmentMode = (CourseEnrollmentMode)(int)dto.EnrollmentMode,
        };

        if (dto.ScormPackage is not null)
        {
            request.ScormPackage = new ScormPackageImport
            {
                ObjectKey = dto.ScormPackage.ObjectKey,
                LaunchPath = dto.ScormPackage.LaunchPath,
                ManifestTitle = dto.ScormPackage.ManifestTitle,
            };
        }

        foreach (var chapter in dto.Chapters)
        {
            var chapterMessage = new ImportChapter { Title = chapter.Title };
            foreach (var lesson in chapter.Lessons)
            {
                chapterMessage.Lessons.Add(new ImportLesson
                {
                    Title = lesson.Title,
                    Html = lesson.Html ?? string.Empty,
                });
            }

            request.Chapters.Add(chapterMessage);
        }

        try
        {
            var reply = await _courseServiceRpcClient.ImportCourseAsync(request, cancellationToken: cancellationToken);
            return reply.Adapt<CourseDetailDto>();
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.ResourceExhausted)
        {
            // The course service rejects an import whose sanitized lessons would not fit in the reply.
            throw new InvalidScormPackageException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
        {
            throw new ArgumentException(ex.Status.Detail);
        }
    }

    public async Task<EnrollmentSummaryDto?> EnrollUserAsync(int courseId, int targetUserId, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::EnrollUserAsync: called with CourseId={CourseId} TargetUserId={TargetUserId} ActingUserId={ActingUserId}",
            courseId, targetUserId, actingUserId);

        var request = new EnrollUserRequest
        {
            CourseId = courseId,
            TargetUserId = targetUserId,
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };

        try
        {
            var reply = await _courseServiceRpcClient.EnrollUserAsync(request);
            return reply.Adapt<EnrollmentSummaryDto>();
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new CourseAuthorizationException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw new InvalidOperationException(ex.Status.Detail);
        }
    }

    public async Task<CourseDetailDto?> GetCourseAsync(int id, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::GetCourseAsync: called with Id={CourseId} ActingUserId={ActingUserId}", id, actingUserId);

        var request = new GetCourseRequest { Id = id, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.GetCourseAsync(request));
    }

    public async Task<PagedCoursesDto> ListCoursesAsync(int page, int pageSize, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::ListCoursesAsync: called with Page={Page} PageSize={PageSize} ActingUserId={ActingUserId}", page, pageSize, actingUserId);

        var request = new ListCoursesRequest { Page = page, PageSize = pageSize, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        var reply = await _courseServiceRpcClient.ListCoursesAsync(request);

        return new PagedCoursesDto { Items = reply.Courses.Adapt<List<CourseSummaryDto>>(), TotalCount = reply.TotalCount };
    }

    public async Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync()
    {
        _logger.LogInformation("GrpcCourseService::ListCategoriesAsync: called");

        var reply = await _courseServiceRpcClient.ListCategoriesAsync(new ListCategoriesRequest());
        return reply.Categories.Adapt<List<CategoryDto>>();
    }

    public async Task<CategoryDto> CreateCategoryAsync(string name)
    {
        _logger.LogInformation("GrpcCourseService::CreateCategoryAsync: called with Name={Name}", name);

        try
        {
            var reply = await _courseServiceRpcClient.CreateCategoryAsync(new CreateCategoryRequest { Name = name });
            return reply.Adapt<CategoryDto>();
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
        {
            throw new ArgumentException(ex.Status.Detail);
        }
    }

    public async Task<bool> DeleteCategoryAsync(int id)
    {
        _logger.LogInformation("GrpcCourseService::DeleteCategoryAsync: called with Id={CategoryId}", id);

        try
        {
            var reply = await _courseServiceRpcClient.DeleteCategoryAsync(new DeleteCategoryRequest { Id = id });
            return reply.Deleted;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw new InvalidOperationException(ex.Status.Detail);
        }
    }

    public async Task<CourseDetailDto?> AddChapterAsync(int courseId, string title, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::AddChapterAsync: called with CourseId={CourseId} ActingUserId={ActingUserId}", courseId, actingUserId);

        var request = new AddChapterRequest { CourseId = courseId, Title = title, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.AddChapterAsync(request));
    }

    public async Task<CourseDetailDto?> RenameChapterAsync(int courseId, int chapterId, string title, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::RenameChapterAsync: called with CourseId={CourseId} ChapterId={ChapterId} ActingUserId={ActingUserId}",
            courseId, chapterId, actingUserId);

        var request = new RenameChapterRequest { CourseId = courseId, ChapterId = chapterId, Title = title, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.RenameChapterAsync(request));
    }

    public async Task<CourseDetailDto?> MoveChapterAsync(int courseId, int chapterId, AppMoveDirection direction, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::MoveChapterAsync: called with CourseId={CourseId} ChapterId={ChapterId} Direction={Direction} ActingUserId={ActingUserId}",
            courseId, chapterId, direction, actingUserId);

        var request = new MoveChapterRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            Direction = direction.Adapt<RpcMoveDirection>(),
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.MoveChapterAsync(request));
    }

    public async Task<CourseDetailDto?> RemoveChapterAsync(int courseId, int chapterId, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::RemoveChapterAsync: called with CourseId={CourseId} ChapterId={ChapterId} ActingUserId={ActingUserId}",
            courseId, chapterId, actingUserId);

        var request = new RemoveChapterRequest { CourseId = courseId, ChapterId = chapterId, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.RemoveChapterAsync(request));
    }

    public async Task<CourseDetailDto?> AddLessonAsync(int courseId, int chapterId, AddLessonDto dto, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::AddLessonAsync: called with CourseId={CourseId} ChapterId={ChapterId} ActingUserId={ActingUserId}",
            courseId, chapterId, actingUserId);

        var request = new AddLessonRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            Title = dto.Title,
            Content = dto.Content ?? string.Empty,
            IncludeInPreview = dto.IncludeInPreview,
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.AddLessonAsync(request));
    }

    public async Task<AddedLessonDto?> AddLessonWithPartsAsync(int courseId, int chapterId, AddLessonDto dto,
        IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::AddLessonWithPartsAsync: called with CourseId={CourseId} ChapterId={ChapterId} ActingUserId={ActingUserId}",
            courseId, chapterId, actingUserId);

        var request = new AddLessonWithPartsRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            Title = dto.Title,
            IncludeInPreview = dto.IncludeInPreview,
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        request.Parts.AddRange(parts.Select(ToLessonPartInput));

        return await CallOrDefaultAsync(
            () => _courseServiceRpcClient.AddLessonWithPartsAsync(request),
            reply => new AddedLessonDto { LessonId = reply.LessonId, Course = reply.Course.Adapt<CourseDetailDto>() });
    }

    public async Task<CourseDetailDto?> UpdateLessonAsync(int courseId, int chapterId, int lessonId, UpdateLessonDto dto, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::UpdateLessonAsync: called with CourseId={CourseId} ChapterId={ChapterId} LessonId={LessonId} ActingUserId={ActingUserId}",
            courseId, chapterId, lessonId, actingUserId);

        var request = new UpdateLessonRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            LessonId = lessonId,
            Title = dto.Title,
            Content = dto.Content,
            IncludeInPreview = dto.IncludeInPreview,
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.UpdateLessonAsync(request));
    }

    public async Task<CourseDetailDto?> MoveLessonAsync(int courseId, int chapterId, int lessonId, AppMoveDirection direction, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::MoveLessonAsync: called with CourseId={CourseId} ChapterId={ChapterId} LessonId={LessonId} Direction={Direction} ActingUserId={ActingUserId}",
            courseId, chapterId, lessonId, direction, actingUserId);

        var request = new MoveLessonRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            LessonId = lessonId,
            Direction = direction.Adapt<RpcMoveDirection>(),
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.MoveLessonAsync(request));
    }

    public async Task<CourseDetailDto?> RemoveLessonAsync(int courseId, int chapterId, int lessonId, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::RemoveLessonAsync: called with CourseId={CourseId} ChapterId={ChapterId} LessonId={LessonId} ActingUserId={ActingUserId}",
            courseId, chapterId, lessonId, actingUserId);

        var request = new RemoveLessonRequest { CourseId = courseId, ChapterId = chapterId, LessonId = lessonId, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.RemoveLessonAsync(request));
    }

    public async Task<UpdateCourseDetailsResultDto?> UpdateCourseDetailsAsync(int courseId, UpdateCourseDetailsDto dto, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::UpdateCourseDetailsAsync: called with CourseId={CourseId} ActingUserId={ActingUserId}", courseId, actingUserId);

        var request = dto.Adapt<UpdateCourseDetailsRequest>();
        request.CourseId = courseId;
        request.ActingUserId = actingUserId;
        request.ActingIsAdmin = isAdmin;

        try
        {
            var reply = await _courseServiceRpcClient.UpdateCourseDetailsAsync(request);
            return new UpdateCourseDetailsResultDto
            {
                Course = reply.Course.Adapt<CourseDetailDto>(),
                OrphanedStorageObjectKeys = [.. reply.OrphanedStorageObjectKeys],
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new CourseAuthorizationException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw new InvalidOperationException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
        {
            throw new ArgumentException(ex.Status.Detail);
        }
    }

    public async Task<CourseDetailDto?> PublishCourseAsync(int courseId, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::PublishCourseAsync: called with CourseId={CourseId} ActingUserId={ActingUserId}", courseId, actingUserId);

        var request = new PublishCourseRequest { CourseId = courseId, ActingUserId = actingUserId, ActingIsAdmin = isAdmin };
        return await CallOrDefaultAsync(() => _courseServiceRpcClient.PublishCourseAsync(request));
    }

    public async Task<CourseDetailDto?> ReplaceLessonPartsAsync(
        int courseId, int chapterId, int lessonId, IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::ReplaceLessonPartsAsync: called with CourseId={CourseId} ChapterId={ChapterId} LessonId={LessonId} ActingUserId={ActingUserId}",
            courseId, chapterId, lessonId, actingUserId);

        var request = new ReplaceLessonPartsRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            LessonId = lessonId,
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        request.Parts.AddRange(parts.Select(ToLessonPartInput));

        return await CallOrDefaultAsync(() => _courseServiceRpcClient.ReplaceLessonPartsAsync(request));
    }

    public async Task<CourseDetailDto?> AppendLessonPartsAsync(
        int courseId, int chapterId, int lessonId, IReadOnlyList<ReplaceLessonPartInputDto> parts, int actingUserId, bool isAdmin)
    {
        _logger.LogInformation("GrpcCourseService::AppendLessonPartsAsync: called with CourseId={CourseId} ChapterId={ChapterId} LessonId={LessonId} ActingUserId={ActingUserId}",
            courseId, chapterId, lessonId, actingUserId);

        var request = new ReplaceLessonPartsRequest
        {
            CourseId = courseId,
            ChapterId = chapterId,
            LessonId = lessonId,
            ActingUserId = actingUserId,
            ActingIsAdmin = isAdmin,
        };
        request.Parts.AddRange(parts.Select(ToLessonPartInput));

        return await CallOrDefaultAsync(() => _courseServiceRpcClient.AppendLessonPartsAsync(request));
    }

    public async Task<UnpublishCourseResultDto?> UnpublishCourseAsync(int courseId, int actingUserId)
    {
        _logger.LogInformation("GrpcCourseService::UnpublishCourseAsync: called with CourseId={CourseId} ActingUserId={ActingUserId}", courseId, actingUserId);

        var request = new UnpublishCourseRequest { CourseId = courseId, ActingUserId = actingUserId };

        try
        {
            var reply = await _courseServiceRpcClient.UnpublishCourseAsync(request);
            return reply.Found ? new UnpublishCourseResultDto { AffectedEnrollmentCount = reply.AffectedEnrollmentCount } : null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw new InvalidOperationException(ex.Status.Detail);
        }
    }

    public async Task<DeleteCourseResultDto?> DeleteCourseAsync(int courseId, int actingUserId, bool force)
    {
        _logger.LogInformation("GrpcCourseService::DeleteCourseAsync: called with CourseId={CourseId} ActingUserId={ActingUserId} Force={Force}",
            courseId, actingUserId, force);

        var request = new DeleteCourseRequest { CourseId = courseId, ActingUserId = actingUserId, Force = force };

        try
        {
            var reply = await _courseServiceRpcClient.DeleteCourseAsync(request);
            if (!reply.Found)
                return null;

            return new DeleteCourseResultDto
            {
                RemovedEnrollmentCount = reply.RemovedEnrollmentCount,
                PaidEnrollmentCount = reply.PaidEnrollmentCount,
                StorageObjectKeys = [.. reply.StorageObjectKeys],
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw new CourseDeletionBlockedException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new CourseAuthorizationException(ex.Status.Detail);
        }
    }

    public async Task<PagedCourseEnrollmentsDto?> ListCourseEnrollmentsAsync(int courseId, int actingUserId, int page, int pageSize)
    {
        _logger.LogInformation("GrpcCourseService::ListCourseEnrollmentsAsync: called with CourseId={CourseId} ActingUserId={ActingUserId} Page={Page} PageSize={PageSize}",
            courseId, actingUserId, page, pageSize);

        var request = new ListCourseEnrollmentsRequest
        {
            CourseId = courseId,
            ActingUserId = actingUserId,
            Page = page,
            PageSize = pageSize,
        };

        try
        {
            var reply = await _courseServiceRpcClient.ListCourseEnrollmentsAsync(request);
            return new PagedCourseEnrollmentsDto
            {
                TotalCount = reply.TotalCount,
                Items = [.. reply.Items.Select(ToCourseEnrollmentDto)],
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<RemoveEnrollmentResultDto?> RemoveEnrollmentAsync(int courseId, int enrollmentId, int actingUserId)
    {
        _logger.LogInformation("GrpcCourseService::RemoveEnrollmentAsync: called with CourseId={CourseId} EnrollmentId={EnrollmentId} ActingUserId={ActingUserId}",
            courseId, enrollmentId, actingUserId);

        var request = new RemoveCourseEnrollmentRequest { CourseId = courseId, EnrollmentId = enrollmentId, ActingUserId = actingUserId };
        var reply = await _courseServiceRpcClient.RemoveCourseEnrollmentAsync(request);

        if (!reply.Found)
            return null;

        return new RemoveEnrollmentResultDto
        {
            UserId = reply.UserId,
            WasPaid = reply.WasPaid,
            PricePaid = decimal.Parse(reply.PricePaid, CultureInfo.InvariantCulture),
        };
    }

    // Hand-built for the same reason as the server side: Mapster leaves Timestamp fields at their
    // epoch default rather than converting them back to DateTime.
    private static CourseEnrollmentDto ToCourseEnrollmentDto(CourseEnrollmentReply reply) => new()
    {
        Id = reply.Id,
        UserId = reply.UserId,
        Status = (AppEnrollmentStatus)(int)reply.Status,
        PricePaid = decimal.Parse(reply.PricePaid, CultureInfo.InvariantCulture),
        EnrolledAt = reply.EnrolledAt.ToDateTime(),
        CompletedAt = reply.CompletedAt is null ? null : reply.CompletedAt.ToDateTime(),
        TotalLessonCount = reply.TotalLessonCount,
        CompletedLessonCount = reply.CompletedLessonCount,
        ProgressPercent = reply.TotalLessonCount > 0
            ? (int)Math.Round(reply.CompletedLessonCount * 100.0 / reply.TotalLessonCount, MidpointRounding.AwayFromZero)
            : 0,
    };

    // Mapster's top-level Adapt<T>() isn't trusted here to populate nested `repeated` fields
    // correctly (same reasoning as RpcCourseService.ToReply/ToEnrollmentReply on the server side) —
    // build the message scalar-first, then fill QuizQuestions/Options manually. Without this, quiz
    // parts round-trip with an empty QuizQuestions list, which the domain then rejects as invalid.
    private static LessonPartInput ToLessonPartInput(ReplaceLessonPartInputDto dto)
    {
        var input = dto.Adapt<LessonPartInput>();
        input.QuizQuestions.Clear();

        if (dto.QuizQuestions is not null)
        {
            input.QuizQuestions.AddRange(dto.QuizQuestions.Select(q =>
            {
                var question = q.Adapt<QuizQuestionInput>();
                question.Options.Clear();
                question.Options.AddRange(q.Options.Adapt<List<QuizOptionInput>>());
                return question;
            }));
        }

        input.Files.Clear();
        if (dto.Files is not null)
            input.Files.AddRange(dto.Files.Select(f => f.Adapt<LessonPartFileInput>()));

        input.Cards.Clear();
        if (dto.Cards is not null)
            input.Cards.AddRange(dto.Cards.Select(c => c.Adapt<LessonCardInput>()));

        input.Tabs.Clear();
        if (dto.Tabs is not null)
            input.Tabs.AddRange(dto.Tabs.Select(t => t.Adapt<LessonTabInput>()));

        return input;
    }

    private static Task<CourseDetailDto?> CallOrDefaultAsync(Func<AsyncUnaryCall<CourseDetailReply>> call) =>
        CallOrDefaultAsync(call, reply => reply.Adapt<CourseDetailDto>());

    private static async Task<TResult?> CallOrDefaultAsync<TReply, TResult>(Func<AsyncUnaryCall<TReply>> call, Func<TReply, TResult> map)
        where TResult : class
    {
        try
        {
            var reply = await call();
            return map(reply);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            throw new CourseAuthorizationException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw new InvalidOperationException(ex.Status.Detail);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
        {
            throw new ArgumentException(ex.Status.Detail);
        }
    }
}

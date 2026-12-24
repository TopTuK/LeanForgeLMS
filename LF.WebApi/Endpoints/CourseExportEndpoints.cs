using System.Security.Claims;
using LF.AppDomain.Models.User.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.Services.CourseExport;
using LF.WebApi.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LF.WebApi.Endpoints;

// The author's export of a course, published or not. Kept out of CourseEndpoints because the PDF
// needs MinIO and the renderer as well as the authoring service that reads the course.
public sealed class CourseExportEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/courses").WithTags("Courses").RequireAuthorization("CourseCreatorOrAdmin");

        group.MapGet("/{id:int}/export/pdf", async Task<Results<FileContentHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, string? lang, ClaimsPrincipal user, ICourseExportService courseExportService, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            if (userId is null) return TypedResults.Unauthorized();

            try
            {
                var file = await courseExportService.ExportCoursePdfAsync(id, userId.Value, user.IsInRole(nameof(UserRole.Admin)), lang, ct);
                return file is null ? TypedResults.NotFound() : TypedResults.File(file.Content, "application/pdf", file.FileName);
            }
            catch (CourseAuthorizationException)
            {
                return TypedResults.Forbid();
            }
        });
    }
}

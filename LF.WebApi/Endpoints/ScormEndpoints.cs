using System.IO.Compression;
using System.Security.Claims;
using LF.Application.Common.Exceptions;
using LF.Application.Common.Interfaces;
using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Enrollment;
using LF.Application.Services.CourseAuthoring;
using LF.Application.Services.EnrollmentLearning;
using LF.AppDomain.Models.User.Enums;
using LF.WebApi.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;

namespace LF.WebApi.Endpoints;

public sealed class ScormEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").WithTags("Scorm").RequireAuthorization();

        group.MapGet("/courses/{id:int}/scorm/files/{**assetPath}", async Task<Results<FileContentHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, string assetPath, ClaimsPrincipal user, ICourseAuthoringService courseService,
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

            if (course is null || !course.IsScormCourse || string.IsNullOrWhiteSpace(course.ScormPackageObjectKey))
                return TypedResults.NotFound();

            var file = await ReadPackageFileAsync(course.ScormPackageObjectKey, assetPath, fileStorageService, ct);
            return file is null ? TypedResults.NotFound() : TypedResults.File(file.Content, file.ContentType);
        });

        group.MapGet("/enrollments/{id:int}/scorm/files/{**assetPath}", async Task<Results<FileContentHttpResult, UnauthorizedHttpResult, NotFound, ForbidHttpResult>>
            (int id, string assetPath, ClaimsPrincipal user, IEnrollmentLearningService enrollmentService,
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

            if (enrollment is null || enrollment.IsCourseUnavailable || !enrollment.IsScormCourse
                || string.IsNullOrWhiteSpace(enrollment.ScormPackageObjectKey))
            {
                return TypedResults.NotFound();
            }

            var file = await ReadPackageFileAsync(enrollment.ScormPackageObjectKey, assetPath, fileStorageService, ct);
            return file is null ? TypedResults.NotFound() : TypedResults.File(file.Content, file.ContentType);
        });
    }

    private static async Task<ScormPackageFile?> ReadPackageFileAsync(
        string objectKey,
        string assetPath,
        IFileStorageService fileStorageService,
        CancellationToken ct)
    {
        var normalizedPath = NormalizeAssetPath(assetPath);
        if (normalizedPath is null)
            return null;

        var download = await fileStorageService.DownloadAsync(objectKey, ct);
        if (download is null)
            return null;

        await using var content = download.Content;
        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: false);
        var entry = FindEntry(archive, normalizedPath);
        if (entry is null)
            return null;

        await using var entryStream = entry.Open();
        using var buffer = new MemoryStream();
        await entryStream.CopyToAsync(buffer, ct);

        return new ScormPackageFile(buffer.ToArray(), GetContentType(normalizedPath));
    }

    private static string? NormalizeAssetPath(string? assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;

        var parts = assetPath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var stack = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            if (part is "." or "..")
                return null;

            stack.Add(part);
        }

        return stack.Count == 0 ? null : string.Join('/', stack);
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string path)
    {
        ZipArchiveEntry? caseInsensitiveMatch = null;
        var ambiguous = false;

        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (string.Equals(name, path, StringComparison.Ordinal))
                return entry;

            if (string.Equals(name, path, StringComparison.OrdinalIgnoreCase))
            {
                ambiguous |= caseInsensitiveMatch is not null;
                caseInsensitiveMatch = entry;
            }
        }

        return ambiguous ? null : caseInsensitiveMatch;
    }

    private static string GetContentType(string path)
        => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" or ".htm" => "text/html; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".mjs" => "text/javascript; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".xml" => "application/xml; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".ico" => "image/x-icon",
            ".mp4" => "video/mp4",
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            _ => "application/octet-stream",
        };

    private sealed record ScormPackageFile(byte[] Content, string ContentType);
}

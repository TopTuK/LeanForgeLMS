namespace LF.Application.Services.Scorm;

public static class ScormPackageLimits
{
    public const long MaxPackageBytes = 25 * 1024 * 1024;
    public const long MaxUncompressedBytes = 50L * 1024 * 1024;
    public const long MaxHtmlBytes = 8L * 1024 * 1024;
    public const int MaxEntries = 2_000;
    public const int MaxChapters = 100;
    public const int MaxLessons = 500;
    public const int MaxItemDepth = 32;

    // Sanitized lesson HTML of one imported course. The import reply carries all of it, so it has to
    // stay below GrpcMaxMessageBytes or lf-webapi would reject a reply for a draft it already saved.
    public const long MaxImportedHtmlBytes = 12L * 1024 * 1024;

    // gRPC message limit shared by the course service host and its clients in lf-webapi.
    public const int GrpcMaxMessageBytes = 16 * 1024 * 1024;
}

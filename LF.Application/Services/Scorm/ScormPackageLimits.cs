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
}

using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Scorm;

namespace LF.Application.Services.Scorm;

internal static class ScormCourseOutlineMapper
{
    // LFCourses chapter and lesson titles are varchar(200).
    private const int MaxTitleLength = 200;
    private const string FallbackItemTitle = "Untitled";

    public static IReadOnlyList<ImportChapterDto> ToChapters(ScormPackageReadResult outline)
    {
        ArgumentNullException.ThrowIfNull(outline);

        return outline.Chapters.Select(chapter => new ImportChapterDto
        {
            Title = RequiredTitle(chapter.Title),
            Lessons = chapter.Lessons.Select(lesson => new ImportLessonDto
            {
                Title = RequiredTitle(lesson.Title),
                Html = lesson.Html,
            }).ToList(),
        }).ToList();
    }

    private static string RequiredTitle(string? value)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? FallbackItemTitle : value.Trim();
        if (trimmed.Length <= MaxTitleLength)
            return trimmed;

        // varchar(200) counts UTF-16 code units; the cut must not split a surrogate pair (emoji).
        var length = char.IsHighSurrogate(trimmed[MaxTitleLength - 1]) ? MaxTitleLength - 1 : MaxTitleLength;
        return trimmed[..length];
    }
}

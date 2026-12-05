using System.Net;
using System.Text.RegularExpressions;
using LF.Application.ModelDto.Course;
using LF.Application.ModelDto.Scorm;

namespace LF.Application.Services.Scorm;

internal static partial class ScormCourseOutlineMapper
{
    // LFCourses title, chapter and lesson titles are varchar(200); ShortIntroduction is varchar(500).
    private const int MaxTitleLength = 200;
    private const int MaxShortIntroductionLength = 500;
    private const string FallbackCourseTitle = "Imported course";
    private const string FallbackItemTitle = "Untitled";

    public static ImportCourseDto ToImportDto(ScormCourseOutline outline, int categoryId)
    {
        ArgumentNullException.ThrowIfNull(outline);

        var title = RequiredTitle(FirstNonEmpty(outline.OrganizationTitle, outline.LomTitle), FallbackCourseTitle);
        var descriptionSource = string.IsNullOrWhiteSpace(outline.LomDescription) ? title : outline.LomDescription.Trim();
        var plain = ToPlainText(descriptionSource);
        if (string.IsNullOrWhiteSpace(plain))
        {
            plain = title;
            descriptionSource = title;
        }

        return new ImportCourseDto
        {
            CategoryId = categoryId,
            Title = title,
            ShortIntroduction = Truncate(plain, MaxShortIntroductionLength),
            Description = descriptionSource,
            Chapters = outline.Chapters.Select(chapter => new ImportChapterDto
            {
                Title = RequiredTitle(chapter.Title, FallbackItemTitle),
                Lessons = chapter.Lessons.Select(lesson => new ImportLessonDto
                {
                    Title = RequiredTitle(lesson.Title, FallbackItemTitle),
                    Html = lesson.Html,
                }).ToList(),
            }).ToList(),
        };
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.Select(value => value?.Trim()).FirstOrDefault(value => !string.IsNullOrEmpty(value));

    private static string RequiredTitle(string? value, string fallback)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        return Truncate(trimmed, MaxTitleLength);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private static string ToPlainText(string value)
    {
        var withoutTags = TagRegex().Replace(value, " ");
        return WhitespaceRegex().Replace(WebUtility.HtmlDecode(withoutTags), " ").Trim();
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}

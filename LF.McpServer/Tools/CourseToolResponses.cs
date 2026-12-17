using LF.Application.ModelDto.Course;

namespace LF.McpServer.Tools;

public sealed record CourseListResponse(IReadOnlyList<CourseListItem> Courses, int TotalCount, int Page, int PageSize);

public sealed record CourseListItem(int Id, string Title, string ShortIntroduction, string Category, bool IsPublished, int ChapterCount);

public sealed record CategoryItem(int Id, string Name, bool IsDefault);

public sealed record CourseOutlineResponse(
    int Id,
    string Title,
    string ShortIntroduction,
    string Description,
    string Category,
    bool IsPublished,
    bool IsScormCourse,
    IReadOnlyList<ChapterOutline> Chapters);

public sealed record ChapterOutline(int Id, string Title, int Position, IReadOnlyList<LessonOutline> Lessons);

public sealed record LessonOutline(int Id, string Title, int Position, bool IncludeInPreview, IReadOnlyList<string> PartTypes);

public sealed record LessonResponse(
    int CourseId,
    int ChapterId,
    int Id,
    string Title,
    string Content,
    bool IncludeInPreview,
    IReadOnlyList<LessonPartView> Parts);

// Mirrors McpLessonPart so a client can read a lesson, edit the list and send it back to replace_lesson_parts.
public sealed record LessonPartView(
    int Id,
    string Type,
    string? Html,
    int? StorageObjectId,
    string? ContentType,
    IReadOnlyList<McpQuizQuestion>? QuizQuestions,
    int? QuizPassThresholdPercent,
    IReadOnlyList<LessonFileView>? Files,
    IReadOnlyList<McpLessonCard>? Cards,
    IReadOnlyList<McpLessonTab>? Tabs);

public sealed record LessonFileView(string FileName, int StorageObjectId, string ContentType, long SizeBytes);

public sealed record LessonWriteResponse(int CourseId, int ChapterId, int LessonId, LessonResponse Lesson);

public sealed record ChapterWriteResponse(int CourseId, int ChapterId, CourseOutlineResponse Course);

internal static class CourseToolMapping
{
    public static CourseListItem ToListItem(CourseSummaryDto course) =>
        new(course.Id, course.Title, course.ShortIntroduction, course.CategoryName, course.IsPublished, course.ChapterCount);

    public static CourseOutlineResponse ToOutline(CourseDetailDto course) => new(
        course.Id,
        course.Title,
        course.ShortIntroduction,
        course.Description,
        course.CategoryName,
        course.IsPublished,
        course.IsScormCourse,
        [.. course.Chapters.OrderBy(c => c.SortOrder).Select((chapter, chapterIndex) => new ChapterOutline(
            chapter.Id,
            chapter.Title,
            chapterIndex + 1,
            [.. chapter.Lessons.OrderBy(l => l.SortOrder).Select((lesson, lessonIndex) => new LessonOutline(
                lesson.Id,
                lesson.Title,
                lessonIndex + 1,
                lesson.IncludeInPreview,
                [.. lesson.Parts.OrderBy(p => p.SortOrder).Select(p => p.PartType.ToString())]))]))]);

    public static LessonResponse? FindLesson(CourseDetailDto course, int lessonId)
    {
        foreach (var chapter in course.Chapters)
        {
            var lesson = chapter.Lessons.FirstOrDefault(l => l.Id == lessonId);
            if (lesson is not null)
                return ToLesson(course.Id, chapter.Id, lesson);
        }

        return null;
    }

    public static LessonResponse ToLesson(int courseId, int chapterId, LessonDto lesson) => new(
        courseId,
        chapterId,
        lesson.Id,
        lesson.Title,
        lesson.Content,
        lesson.IncludeInPreview,
        [.. lesson.Parts.OrderBy(p => p.SortOrder).Select(ToPartView)]);

    private static LessonPartView ToPartView(LessonPartDto part) => new(
        part.Id,
        part.PartType.ToString(),
        part.Html,
        part.StorageObjectId,
        part.StorageObjectContentType,
        part.QuizQuestions.Count == 0 ? null :
            [.. part.QuizQuestions.OrderBy(q => q.SortOrder).Select(q => new McpQuizQuestion(
                q.Text,
                q.QuestionType.ToString(),
                [.. q.Options.OrderBy(o => o.SortOrder).Select(o => new McpQuizOption(o.Text, o.IsCorrect))]))],
        part.QuizPassThresholdPercent,
        part.Files.Count == 0 ? null :
            [.. part.Files.OrderBy(f => f.SortOrder).Select(f => new LessonFileView(f.FileName, f.StorageObjectId, f.StorageObjectContentType, f.StorageObjectSizeBytes))],
        part.Cards.Count == 0 ? null : [.. part.Cards.OrderBy(c => c.SortOrder).Select(c => new McpLessonCard(c.Title, c.Description))],
        part.Tabs.Count == 0 ? null : [.. part.Tabs.OrderBy(t => t.SortOrder).Select(t => new McpLessonTab(t.Title, t.Text))]);
}

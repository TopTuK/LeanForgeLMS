using LF.AppDomain.Entities.Course;

namespace LF.AppDomainTests.Entities.CourseAggregate;

public class LessonTests
{
    private static Lesson CreateLesson()
    {
        var category = Category.Create("Backend");
        var course = Course.Create("Title", "Short intro", "Description", category, 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        return chapter.AddLesson("Lesson 1", "Initial content", includeInPreview: false);
    }

    [Fact]
    public void UpdateContent_NullClearsToEmptyString()
    {
        // Arrange
        var lesson = CreateLesson();

        // Act
        lesson.UpdateContent(null);

        // Assert
        Assert.Equal(string.Empty, lesson.Content);
    }

    [Fact]
    public void UpdateContent_SetsNewContent()
    {
        // Arrange
        var lesson = CreateLesson();

        // Act
        lesson.UpdateContent("Updated content");

        // Assert
        Assert.Equal("Updated content", lesson.Content);
    }

    [Fact]
    public void SetIncludeInPreview_TogglesFlag()
    {
        // Arrange
        var lesson = CreateLesson();

        // Act
        lesson.SetIncludeInPreview(true);

        // Assert
        Assert.True(lesson.IncludeInPreview);
    }

    [Fact]
    public void Rename_EmptyTitle_Throws()
    {
        // Arrange
        var lesson = CreateLesson();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => lesson.Rename(""));
    }

    [Fact]
    public void AppendParts_KeepsExistingPartsAndNumbersTheNewOnesAfterThem()
    {
        var lesson = CreateLesson();
        lesson.ReplaceParts([new LessonPartInput(LF.AppDomain.Models.Course.Enums.LessonPartType.Text, "<p>A</p>", null)]);
        var first = lesson.Parts.Single();

        lesson.AppendParts([
            new LessonPartInput(LF.AppDomain.Models.Course.Enums.LessonPartType.Text, "<p>B</p>", null),
            new LessonPartInput(LF.AppDomain.Models.Course.Enums.LessonPartType.Text, "<p>C</p>", null),
        ]);

        Assert.Same(first, lesson.Parts[0]);
        Assert.Equal([1, 2, 3], lesson.Parts.Select(p => p.SortOrder));
        Assert.Equal(["<p>A</p>", "<p>B</p>", "<p>C</p>"], lesson.Parts.Select(p => p.Html));
    }

    [Fact]
    public void AppendParts_EmptyList_Throws()
    {
        var lesson = CreateLesson();

        Assert.Throws<ArgumentException>(() => lesson.AppendParts([]));
    }
}

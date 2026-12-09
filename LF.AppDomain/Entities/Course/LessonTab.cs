namespace LF.AppDomain.Entities.Course;

public sealed class LessonTab
{
    public const int MaxTitleLength = 200;
    public const int MaxTextLength = 1000;

    private LessonTab()
    {
    }

    public int Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Text { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public int LessonPartId { get; private set; }

    internal static LessonTab Create(string title, string text, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Tab title cannot be empty.", nameof(title));

        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Tab text cannot be empty.", nameof(text));

        var trimmedTitle = title.Trim();
        var trimmedText = text.Trim();

        if (trimmedTitle.Length > MaxTitleLength)
            throw new ArgumentException($"Tab title cannot exceed {MaxTitleLength} characters.", nameof(title));

        if (trimmedText.Length > MaxTextLength)
            throw new ArgumentException($"Tab text cannot exceed {MaxTextLength} characters.", nameof(text));

        return new LessonTab
        {
            Title = trimmedTitle,
            Text = trimmedText,
            SortOrder = sortOrder,
        };
    }
}

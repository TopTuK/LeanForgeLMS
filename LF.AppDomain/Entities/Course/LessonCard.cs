namespace LF.AppDomain.Entities.Course;

public sealed class LessonCard
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 1000;

    private LessonCard()
    {
    }

    public int Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public int LessonPartId { get; private set; }

    internal static LessonCard Create(string title, string description, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Card title cannot be empty.", nameof(title));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Card description cannot be empty.", nameof(description));

        var trimmedTitle = title.Trim();
        var trimmedDescription = description.Trim();

        if (trimmedTitle.Length > MaxTitleLength)
            throw new ArgumentException($"Card title cannot exceed {MaxTitleLength} characters.", nameof(title));

        if (trimmedDescription.Length > MaxDescriptionLength)
            throw new ArgumentException($"Card description cannot exceed {MaxDescriptionLength} characters.", nameof(description));

        return new LessonCard
        {
            Title = trimmedTitle,
            Description = trimmedDescription,
            SortOrder = sortOrder,
        };
    }
}

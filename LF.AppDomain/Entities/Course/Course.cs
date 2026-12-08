using LF.AppDomain.Entities.Storage;
using LF.AppDomain.Models.Course.Enums;

namespace LF.AppDomain.Entities.Course;

public sealed class Course
{
    private readonly List<Chapter> _chapters = [];

    private Course()
    {
    }

    public int Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string ShortIntroduction { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public CourseCoverType CoverType { get; private set; } = CourseCoverType.None;
    public CourseCoverColor? CoverColor { get; private set; }
    public int? CoverImageStorageObjectId { get; private set; }
    public StorageObject? CoverImageStorageObject { get; private set; }
    public bool IsPublished { get; private set; }
    public CoursePricingType PricingType { get; private set; }
    public decimal? Price { get; private set; }
    public CourseEnrollmentMode EnrollmentMode { get; private set; }
    public string? ScormPackageObjectKey { get; private set; }
    public string? ScormLaunchPath { get; private set; }
    public string? ScormManifestTitle { get; private set; }
    public bool IsScormCourse => !string.IsNullOrWhiteSpace(ScormPackageObjectKey) && !string.IsNullOrWhiteSpace(ScormLaunchPath);
    public int CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;
    public int CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public IReadOnlyList<Chapter> Chapters => _chapters.AsReadOnly();

    // A paid course must carry a positive ruble price; a free course never carries one.
    public const decimal MaxPrice = 10_000_000m;

    public static Course Create(
        string title,
        string shortIntroduction,
        string description,
        Category category,
        int createdByUserId,
        DateTime createdAt,
        CoursePricingType pricingType = CoursePricingType.Free,
        decimal? price = null,
        CourseEnrollmentMode enrollmentMode = CourseEnrollmentMode.Open)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(createdByUserId, 0);

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Course title cannot be empty.", nameof(title));

        if (string.IsNullOrWhiteSpace(shortIntroduction))
            throw new ArgumentException("Short introduction cannot be empty.", nameof(shortIntroduction));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description cannot be empty.", nameof(description));

        var effectivePrice = ResolvePrice(pricingType, price);

        if (!Enum.IsDefined(enrollmentMode))
            throw new ArgumentException("Unknown course enrollment mode.", nameof(enrollmentMode));

        return new Course
        {
            Title = title.Trim(),
            ShortIntroduction = shortIntroduction.Trim(),
            Description = description.Trim(),
            Category = category,
            CategoryId = category.Id,
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt,
            IsPublished = false,
            PricingType = pricingType,
            Price = effectivePrice,
            EnrollmentMode = enrollmentMode
        };
    }

    private static decimal? ResolvePrice(CoursePricingType pricingType, decimal? price)
    {
        if (!Enum.IsDefined(pricingType))
            throw new ArgumentException("Unknown course pricing type.", nameof(pricingType));

        if (pricingType != CoursePricingType.Paid)
            return null;

        if (price is not > 0)
            throw new ArgumentException("A paid course requires a price greater than zero.", nameof(price));

        if (price > MaxPrice)
            throw new ArgumentException($"Course price cannot exceed {MaxPrice} rubles.", nameof(price));

        return decimal.Round(price.Value, 2);
    }

    // Only a draft is editable: enrollment and checkout both require a published course, so changing
    // price or enrollment mode here can never affect a student who has already enrolled or paid.
    public void UpdateDetails(
        string title,
        string shortIntroduction,
        string description,
        Category category,
        CoursePricingType pricingType,
        decimal? price,
        CourseEnrollmentMode enrollmentMode)
    {
        if (IsPublished)
            throw new InvalidOperationException("Cannot edit the details of a published course.");

        ArgumentNullException.ThrowIfNull(category);

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Course title cannot be empty.", nameof(title));

        if (string.IsNullOrWhiteSpace(shortIntroduction))
            throw new ArgumentException("Short introduction cannot be empty.", nameof(shortIntroduction));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description cannot be empty.", nameof(description));

        var effectivePrice = ResolvePrice(pricingType, price);

        if (!Enum.IsDefined(enrollmentMode))
            throw new ArgumentException("Unknown course enrollment mode.", nameof(enrollmentMode));

        Title = title.Trim();
        ShortIntroduction = shortIntroduction.Trim();
        Description = description.Trim();
        SetCategory(category);
        PricingType = pricingType;
        Price = effectivePrice;
        EnrollmentMode = enrollmentMode;
    }

    public Chapter AddChapter(string title)
    {
        var chapter = Chapter.Create(title, _chapters.Count + 1);
        _chapters.Add(chapter);
        return chapter;
    }

    // The chapter's lessons go with it (cascade), along with their parts, Q&A and pending digest rows.
    public void RemoveChapter(int chapterId)
    {
        var chapter = _chapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException($"Chapter {chapterId} not found on this course.");

        _chapters.Remove(chapter);
        for (var i = 0; i < _chapters.Count; i++)
            _chapters[i].SetSortOrder(i + 1);
    }

    public void MoveChapterUp(int chapterId) => ReorderChapter(chapterId, -1);

    public void MoveChapterDown(int chapterId) => ReorderChapter(chapterId, 1);

    private void ReorderChapter(int chapterId, int delta)
    {
        var index = _chapters.FindIndex(c => c.Id == chapterId);
        if (index < 0)
            throw new InvalidOperationException($"Chapter {chapterId} not found on this course.");

        var targetIndex = index + delta;
        if (targetIndex < 0 || targetIndex >= _chapters.Count)
            return;

        var current = _chapters[index];
        var target = _chapters[targetIndex];
        (var currentOrder, var targetOrder) = (current.SortOrder, target.SortOrder);
        current.SetSortOrder(targetOrder);
        target.SetSortOrder(currentOrder);
        (_chapters[index], _chapters[targetIndex]) = (_chapters[targetIndex], _chapters[index]);
    }

    public void Publish()
    {
        if (IsScormCourse)
        {
            IsPublished = true;
            return;
        }

        if (_chapters.Count == 0)
            throw new InvalidOperationException("Cannot publish a course without chapters.");

        if (_chapters.Any(c => !c.HasLessons))
            throw new InvalidOperationException("Cannot publish a course with empty chapters.");

        IsPublished = true;
    }

    // Enrollments are deliberately left intact: students keep their progress and payment, and
    // regain access as soon as the course is published again.
    public void Unpublish()
    {
        if (!IsPublished)
            throw new InvalidOperationException("Course is not published.");

        IsPublished = false;
    }

    public void Rename(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Course title cannot be empty.", nameof(title));

        Title = title.Trim();
    }

    public void UpdateShortIntroduction(string shortIntroduction)
    {
        if (string.IsNullOrWhiteSpace(shortIntroduction))
            throw new ArgumentException("Short introduction cannot be empty.", nameof(shortIntroduction));

        ShortIntroduction = shortIntroduction.Trim();
    }

    public void UpdateDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description cannot be empty.", nameof(description));

        Description = description.Trim();
    }

    public void SetEnrollmentMode(CourseEnrollmentMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentException("Unknown course enrollment mode.", nameof(mode));

        EnrollmentMode = mode;
    }

    public void SetCategory(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        Category = category;
        CategoryId = category.Id;
    }

    public void SetColorCover(CourseCoverColor color)
    {
        CoverType = CourseCoverType.Color;
        CoverColor = color;
        CoverImageStorageObjectId = null;
        CoverImageStorageObject = null;
    }

    public void SetImageCover(StorageObject storageObject)
    {
        ArgumentNullException.ThrowIfNull(storageObject);

        CoverType = CourseCoverType.Image;
        CoverImageStorageObjectId = storageObject.Id;
        CoverImageStorageObject = storageObject;
        CoverColor = null;
    }

    public void ClearCover()
    {
        CoverType = CourseCoverType.None;
        CoverColor = null;
        CoverImageStorageObjectId = null;
        CoverImageStorageObject = null;
    }

    public void SetScormPackage(string objectKey, string launchPath, string? manifestTitle)
    {
        if (string.IsNullOrWhiteSpace(objectKey))
            throw new ArgumentException("SCORM package object key cannot be empty.", nameof(objectKey));

        if (string.IsNullOrWhiteSpace(launchPath))
            throw new ArgumentException("SCORM launch path cannot be empty.", nameof(launchPath));

        ScormPackageObjectKey = objectKey.Trim();
        ScormLaunchPath = launchPath.Trim();
        ScormManifestTitle = string.IsNullOrWhiteSpace(manifestTitle) ? null : manifestTitle.Trim();
    }
}

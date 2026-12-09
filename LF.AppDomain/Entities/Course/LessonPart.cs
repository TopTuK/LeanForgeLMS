using LF.AppDomain.Entities.Storage;
using LF.AppDomain.Models.Course.Enums;
using LF.AppDomain.Models.Storage.Enums;

namespace LF.AppDomain.Entities.Course;

public sealed class LessonPart
{
    public const int DefaultQuizPassThresholdPercent = 60;
    public const int MaxCardsPerPart = 24;
    public const int MinTabsPerPart = 2;
    public const int MaxTabsPerPart = 8;

    private readonly List<QuizQuestion> _quizQuestions = [];
    private readonly List<LessonPartFile> _files = [];
    private readonly List<LessonCard> _cards = [];
    private readonly List<LessonTab> _tabs = [];

    private LessonPart()
    {
    }

    public int Id { get; private set; }
    public LessonPartType PartType { get; private set; }
    public int SortOrder { get; private set; }
    public string? Html { get; private set; }
    public int? StorageObjectId { get; private set; }
    public StorageObject? StorageObject { get; private set; }
    public int LessonId { get; private set; }
    public IReadOnlyList<QuizQuestion> QuizQuestions => _quizQuestions.AsReadOnly();
    public int? QuizPassThresholdPercent { get; private set; }
    public IReadOnlyList<LessonPartFile> Files => _files.AsReadOnly();
    public IReadOnlyList<LessonCard> Cards => _cards.AsReadOnly();
    public IReadOnlyList<LessonTab> Tabs => _tabs.AsReadOnly();

    internal static LessonPart Create(
        LessonPartType partType,
        int sortOrder,
        string? html,
        StorageObject? storageObject,
        IReadOnlyList<QuizQuestionInput>? quizQuestions = null,
        int? quizPassThresholdPercent = null,
        IReadOnlyList<LessonPartFileInput>? files = null,
        IReadOnlyList<LessonCardInput>? cards = null,
        IReadOnlyList<LessonTabInput>? tabs = null)
    {
        if (partType == LessonPartType.Text)
        {
            if (string.IsNullOrWhiteSpace(html))
                throw new ArgumentException("Text lesson parts require non-empty content.", nameof(html));
        }
        else if (partType == LessonPartType.Quiz)
        {
            ArgumentNullException.ThrowIfNull(quizQuestions);
            if (quizQuestions.Count == 0)
                throw new ArgumentException("Quiz lesson parts require at least one question.", nameof(quizQuestions));

            if (quizPassThresholdPercent is < 1 or > 100)
                throw new ArgumentOutOfRangeException(nameof(quizPassThresholdPercent), "Quiz pass threshold must be between 1 and 100.");
        }
        else if (partType == LessonPartType.Files)
        {
            ArgumentNullException.ThrowIfNull(files);
            if (files.Count == 0)
                throw new ArgumentException("Files lesson parts require at least one file.", nameof(files));
        }
        else if (partType == LessonPartType.Image)
        {
            // A row of images lives in Files; a lone storage object is the legacy single-image shape.
            if (storageObject is null && files is not { Count: > 0 })
                throw new ArgumentException("Image lesson parts require at least one image.", nameof(files));

            if (files is not null && files.Any(f => f.StorageObject?.ObjectType != StorageObjectType.Image))
                throw new ArgumentException("Image lesson parts only accept image storage objects.", nameof(files));
        }
        else if (partType == LessonPartType.Cards)
        {
            ArgumentNullException.ThrowIfNull(cards);
            if (cards.Count is < 1 or > MaxCardsPerPart)
                throw new ArgumentException($"Card lesson parts require between 1 and {MaxCardsPerPart} cards.", nameof(cards));
        }
        else if (partType == LessonPartType.Tabs)
        {
            ArgumentNullException.ThrowIfNull(tabs);
            if (tabs.Count is < MinTabsPerPart or > MaxTabsPerPart)
                throw new ArgumentException($"Tab lesson parts require between {MinTabsPerPart} and {MaxTabsPerPart} tabs.", nameof(tabs));
        }
        else
        {
            ArgumentNullException.ThrowIfNull(storageObject);
        }

        var part = new LessonPart
        {
            PartType = partType,
            SortOrder = sortOrder,
            Html = partType == LessonPartType.Text ? html!.Trim() : null,
            StorageObjectId = storageObject?.Id,
            StorageObject = partType is LessonPartType.Quiz or LessonPartType.Files or LessonPartType.Cards or LessonPartType.Tabs ? null : storageObject,
            QuizPassThresholdPercent = partType == LessonPartType.Quiz ? quizPassThresholdPercent ?? DefaultQuizPassThresholdPercent : null,
        };

        if (partType == LessonPartType.Quiz)
        {
            for (var i = 0; i < quizQuestions!.Count; i++)
                part._quizQuestions.Add(QuizQuestion.Create(quizQuestions[i].Text, quizQuestions[i].QuestionType, i + 1, quizQuestions[i].Options));
        }
        else if (partType is LessonPartType.Files or LessonPartType.Image && files is not null)
        {
            for (var i = 0; i < files.Count; i++)
                part._files.Add(LessonPartFile.Create(files[i].FileName, i + 1, files[i].StorageObject));
        }
        else if (partType == LessonPartType.Cards)
        {
            for (var i = 0; i < cards!.Count; i++)
                part._cards.Add(LessonCard.Create(cards[i].Title, cards[i].Description, i + 1));
        }
        else if (partType == LessonPartType.Tabs)
        {
            for (var i = 0; i < tabs!.Count; i++)
                part._tabs.Add(LessonTab.Create(tabs[i].Title, tabs[i].Text, i + 1));
        }

        return part;
    }
}

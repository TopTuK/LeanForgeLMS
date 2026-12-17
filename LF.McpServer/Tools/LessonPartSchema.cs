using LF.AppDomain.Entities.Course;

namespace LF.McpServer.Tools;

internal static class LessonPartSchema
{
    public static readonly string Text = $"""
        A lesson is an ordered list of parts. Each part has a "type" and only the fields of that type.

        Text: "html" (required). Allowed tags: p, br, span, h1-h3, strong, b, em, i, u, s, mark, sub, sup,
          ul, ol, li, blockquote, pre, code (class "language-xxx"), hr, table/thead/tbody/tfoot/tr/th/td, a, img.
          Anything else (scripts, event attributes, other tags) is removed on save. Links open in a new tab.
        Quiz: "quizQuestions" (at least one) and optional "quizPassThresholdPercent" (1-100).
          Each question: "text", "questionType" ("SingleChoice" = exactly one correct option,
          "MultipleChoice" = at least one), and "options" (at least two, each with "text" and "isCorrect").
        Cards: "cards", 1-{LessonPart.MaxCardsPerPart} items of "title" (max {LessonCard.MaxTitleLength} chars) and
          "description" (max {LessonCard.MaxDescriptionLength} chars), plain text.
        Tabs: "tabs", {LessonPart.MinTabsPerPart}-{LessonPart.MaxTabsPerPart} items of "title" (max {LessonTab.MaxTitleLength} chars) and
          "text" (max {LessonTab.MaxTextLength} chars), plain text.
        Image: "files" (at least one image, each "fileName" + "storageObjectId").
        Files: "files" (at least one, each "fileName" + "storageObjectId").
        Video, Audio: "storageObjectId".

        Media cannot be uploaded through this server. Image, Files, Video and Audio parts can only reuse
        storage object ids that get_lesson already shows; upload new media in the LeanForge course editor.

        replace_lesson_parts overwrites every part of the lesson: read it with get_lesson first and send the
        full list back. append_lesson_parts keeps the existing parts and adds new ones at the end.
        Students enrolled in a published course get a digest email about content changes.
        """;
}

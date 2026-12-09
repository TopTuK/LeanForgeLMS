using LF.AppDomain.Entities.Course;
using LF.Application.ModelDto.Course;
using Mapster;

namespace LF.Application.Common.Mapping;

internal sealed class CourseMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Category, CategoryDto>();

        config.NewConfig<QuizOption, QuizOptionDto>();

        config.NewConfig<QuizQuestion, QuizQuestionDto>()
            .Map(dest => dest.Options, src => src.Options.OrderBy(o => o.SortOrder));

        config.NewConfig<LessonCard, LessonCardDto>();

        config.NewConfig<LessonTab, LessonTabDto>();

        config.NewConfig<LessonPartFile, LessonPartFileDto>()
            .Map(dest => dest.StorageObjectKey, src => src.StorageObject.ObjectKey)
            .Map(dest => dest.StorageObjectContentType, src => src.StorageObject.ContentType)
            .Map(dest => dest.StorageObjectSizeBytes, src => src.StorageObject.SizeBytes);

        config.NewConfig<LessonPart, LessonPartDto>()
            .Map(dest => dest.StorageObjectKey, src => src.StorageObject != null ? src.StorageObject.ObjectKey : null)
            .Map(dest => dest.StorageObjectContentType, src => src.StorageObject != null ? src.StorageObject.ContentType : null)
            .Map(dest => dest.QuizQuestions, src => src.QuizQuestions.OrderBy(q => q.SortOrder))
            .Map(dest => dest.Files, src => src.Files.OrderBy(f => f.SortOrder))
            .Map(dest => dest.Cards, src => src.Cards.OrderBy(c => c.SortOrder))
            .Map(dest => dest.Tabs, src => src.Tabs.OrderBy(t => t.SortOrder));

        config.NewConfig<Lesson, LessonDto>()
            .Map(dest => dest.Parts, src => src.Parts.OrderBy(p => p.SortOrder));

        config.NewConfig<Chapter, ChapterDto>()
            .Map(dest => dest.Lessons, src => src.Lessons.OrderBy(l => l.SortOrder));

        config.NewConfig<Course, CourseDetailDto>()
            .Map(dest => dest.CategoryName, src => src.Category.Name)
            .Map(dest => dest.CoverImageKey, src => src.CoverImageStorageObject != null ? src.CoverImageStorageObject.ObjectKey : null)
            .Map(dest => dest.CoverImageContentType, src => src.CoverImageStorageObject != null ? src.CoverImageStorageObject.ContentType : null)
            .Map(dest => dest.Chapters, src => src.Chapters.OrderBy(c => c.SortOrder));

        config.NewConfig<Course, CourseSummaryDto>()
            .Map(dest => dest.CategoryName, src => src.Category.Name)
            .Map(dest => dest.CoverImageKey, src => src.CoverImageStorageObject != null ? src.CoverImageStorageObject.ObjectKey : null)
            .Map(dest => dest.CoverImageContentType, src => src.CoverImageStorageObject != null ? src.CoverImageStorageObject.ContentType : null)
            .Map(dest => dest.ChapterCount, src => src.Chapters.Count);
    }
}

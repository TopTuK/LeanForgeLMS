using LF.AppDomain.Entities.Course;
using LF.AppDomain.Entities.Payment;
using LF.AppDomain.Entities.Storage;
using LF.AppDomain.Models.Course.Enums;
using LF.AppDomain.Models.Storage.Enums;
using LF.Application.Common.Exceptions;
using LF.Application.Common.Interfaces;
using LF.Application.ModelDto.Course;
using LF.Application.Services.Course;
using LF.ApplicationTests.TestSupport;
using Microsoft.EntityFrameworkCore;
using LF.Application.Services.Notifications;
using LF.Application.Services.Scorm;
using Microsoft.Extensions.Logging.Abstractions;
using MockQueryable.Moq;
using Moq;
using DomainCourse = LF.AppDomain.Entities.Course.Course;
using DomainEnrollment = LF.AppDomain.Entities.Course.Enrollment;

namespace LF.ApplicationTests.Services.Course;

public class CourseServiceTests
{
    // A no-op sanitizer that records its calls; the real allow-list behaviour is covered by GanssHtmlSanitizerTests.
    private static Mock<IHtmlSanitizer> CreateSanitizerMock()
    {
        var mock = new Mock<IHtmlSanitizer>();
        mock.Setup(s => s.Sanitize(It.IsAny<string?>())).Returns((string? html) => html ?? string.Empty);
        return mock;
    }

    private static CourseService CreateService(
        IReadOnlyCollection<DomainCourse> courses,
        IReadOnlyCollection<Category> categories,
        out Mock<IAppDbContext> dbContextMock) =>
        CreateService(courses, categories, [], out dbContextMock);

    private static CourseService CreateService(
        IReadOnlyCollection<DomainCourse> courses,
        IReadOnlyCollection<Category> categories,
        IReadOnlyCollection<StorageObject> storageObjects,
        out Mock<IAppDbContext> dbContextMock,
        Mock<IHtmlSanitizer>? sanitizer = null,
        Mock<ICourseChangeTracker>? tracker = null)
    {
        var coursesMock = courses.ToList().BuildMockDbSet();
        var categoriesMock = categories.ToList().BuildMockDbSet();
        var storageObjectsMock = storageObjects.ToList().BuildMockDbSet();

        dbContextMock = new Mock<IAppDbContext>();
        dbContextMock.SetupGet(c => c.Courses).Returns(coursesMock.Object);
        dbContextMock.SetupGet(c => c.Categories).Returns(categoriesMock.Object);
        dbContextMock.SetupGet(c => c.StorageObjects).Returns(storageObjectsMock.Object);
        dbContextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return new CourseService(NullLogger<CourseService>.Instance, dbContextMock.Object, TimeProvider.System,
            (sanitizer ?? CreateSanitizerMock()).Object, Mock.Of<IEnrollmentNotifier>(), (tracker ?? new Mock<ICourseChangeTracker>()).Object);
    }

    [Fact]
    public async Task CreateCourseAsync_ValidCategory_CreatesCourse()
    {
        // Arrange
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out var dbContextMock);
        var dto = new CreateCourseDto { Title = "Title", ShortIntroduction = "Short", Description = "Description", CategoryId = category.Id };

        // Act
        var result = await service.CreateCourseAsync(dto, createdByUserId: 1);

        // Assert
        Assert.Equal("Title", result.Title);
        Assert.Equal(1, result.CreatedByUserId);
        Assert.False(result.IsPublished);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateCourseAsync_PaidCourse_StoresPriceAndMode()
    {
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out _);
        var dto = new CreateCourseDto
        {
            Title = "Title",
            ShortIntroduction = "Short",
            Description = "Description",
            CategoryId = category.Id,
            PricingType = CoursePricingType.Paid,
            Price = 1990m,
            EnrollmentMode = CourseEnrollmentMode.Managed,
        };

        var result = await service.CreateCourseAsync(dto, createdByUserId: 1);

        Assert.Equal(CoursePricingType.Paid, result.PricingType);
        Assert.Equal(1990m, result.Price);
        Assert.Equal(CourseEnrollmentMode.Managed, result.EnrollmentMode);
    }

    [Fact]
    public async Task CreateCourseAsync_PaidWithoutPrice_ThrowsArgumentException()
    {
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out _);
        var dto = new CreateCourseDto
        {
            Title = "Title",
            ShortIntroduction = "Short",
            Description = "Description",
            CategoryId = category.Id,
            PricingType = CoursePricingType.Paid,
            Price = null,
        };

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateCourseAsync(dto, createdByUserId: 1));
    }

    private static CourseService CreateServiceWithEnrollments(
        IReadOnlyCollection<DomainCourse> courses,
        IReadOnlyCollection<DomainEnrollment> enrollments,
        out Mock<IAppDbContext> dbContextMock,
        Mock<IEnrollmentNotifier>? notifierMock = null)
    {
        var coursesMock = courses.ToList().BuildMockDbSet();
        var enrollmentsMock = enrollments.ToList().BuildMockDbSet();

        dbContextMock = new Mock<IAppDbContext>();
        dbContextMock.SetupGet(c => c.Courses).Returns(coursesMock.Object);
        dbContextMock.SetupGet(c => c.Enrollments).Returns(enrollmentsMock.Object);
        dbContextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return new CourseService(NullLogger<CourseService>.Instance, dbContextMock.Object, TimeProvider.System, CreateSanitizerMock().Object,
            (notifierMock ?? new Mock<IEnrollmentNotifier>()).Object, Mock.Of<ICourseChangeTracker>());
    }

    private static DomainCourse CreatePublishedManagedCourse(int id = 1, int ownerId = 1)
    {
        var course = DomainCourse.Create("Managed", "Short", "Description", Category.Create("Backend"), ownerId, DateTime.UtcNow,
            CoursePricingType.Free, null, CourseEnrollmentMode.Managed);
        EntityIdSetter.SetId(course, id);
        var chapter = course.AddChapter("Chapter 1");
        EntityIdSetter.SetId(chapter.AddLesson("Lesson 1"), 1);
        course.Publish();
        return course;
    }

    [Fact]
    public async Task EnrollUserAsync_ByAdmin_CreatesActiveEnrollment()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var notifierMock = new Mock<IEnrollmentNotifier>();
        var service = CreateServiceWithEnrollments([course], [], out var dbContextMock, notifierMock);

        var result = await service.EnrollUserAsync(course.Id, targetUserId: 7, actingUserId: 42, isAdmin: true);

        Assert.NotNull(result);
        Assert.Equal(EnrollmentStatus.Active, result!.Status);
        Assert.Equal(0m, result.PricePaid);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        notifierMock.Verify(n => n.StageEnrollmentConfirmationAsync(7, "Managed", It.IsAny<CancellationToken>()), Times.Once);
    }

    // Manual enrollment is admin-only, so even the course's own owner is refused — it is the
    // only way into a Managed course and must not be delegable to the author.
    [Fact]
    public async Task EnrollUserAsync_ByOwnerWhoIsNotAdmin_ThrowsAuthorization()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var service = CreateServiceWithEnrollments([course], [], out var dbContextMock);

        await Assert.ThrowsAsync<CourseAuthorizationException>(
            () => service.EnrollUserAsync(course.Id, targetUserId: 7, actingUserId: 1, isAdmin: false));

        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EnrollUserAsync_ByNonOwnerNonAdmin_ThrowsAuthorization()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var service = CreateServiceWithEnrollments([course], [], out _);

        await Assert.ThrowsAsync<CourseAuthorizationException>(
            () => service.EnrollUserAsync(course.Id, targetUserId: 7, actingUserId: 99, isAdmin: false));
    }

    [Fact]
    public async Task EnrollUserAsync_MissingCourse_ReturnsNull()
    {
        var service = CreateServiceWithEnrollments([], [], out _);

        Assert.Null(await service.EnrollUserAsync(courseId: 42, targetUserId: 7, actingUserId: 1, isAdmin: true));
    }

    [Fact]
    public async Task CreateCourseAsync_UnknownCategory_ThrowsArgumentException()
    {
        // Arrange
        var service = CreateService([], [], out _);
        var dto = new CreateCourseDto { Title = "Title", ShortIntroduction = "Short", Description = "Description", CategoryId = 999 };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateCourseAsync(dto, createdByUserId: 1));
    }

    [Fact]
    public async Task CreateCourseAsync_ColorCover_SetsColorCover()
    {
        // Arrange
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out _);
        var dto = new CreateCourseDto
        {
            Title = "Title",
            ShortIntroduction = "Short",
            Description = "Description",
            CategoryId = category.Id,
            CoverType = CourseCoverType.Color,
            CoverColor = CourseCoverColor.Ocean,
        };

        // Act
        var result = await service.CreateCourseAsync(dto, createdByUserId: 1);

        // Assert
        Assert.Equal(CourseCoverType.Color, result.CoverType);
        Assert.Equal(CourseCoverColor.Ocean, result.CoverColor);
        Assert.Null(result.CoverImageKey);
    }

    [Fact]
    public async Task CreateCourseAsync_ValidImageCover_SetsImageCover()
    {
        // Arrange
        var category = Category.Create("Backend");
        var storageObject = StorageObject.Create(StorageObjectType.Image, "images/a.png", "image/png", 100, 1, DateTime.UtcNow);
        var service = CreateService([], [category], [storageObject], out _);
        var dto = new CreateCourseDto
        {
            Title = "Title",
            ShortIntroduction = "Short",
            Description = "Description",
            CategoryId = category.Id,
            CoverType = CourseCoverType.Image,
            CoverImageStorageObjectId = storageObject.Id,
        };

        // Act
        var result = await service.CreateCourseAsync(dto, createdByUserId: 1);

        // Assert
        Assert.Equal(CourseCoverType.Image, result.CoverType);
        Assert.Equal("images/a.png", result.CoverImageKey);
        Assert.Equal("image/png", result.CoverImageContentType);
    }

    [Fact]
    public async Task CreateCourseAsync_UnknownImageCover_ThrowsArgumentException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out _);
        var dto = new CreateCourseDto
        {
            Title = "Title",
            ShortIntroduction = "Short",
            Description = "Description",
            CategoryId = category.Id,
            CoverType = CourseCoverType.Image,
            CoverImageStorageObjectId = 999,
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateCourseAsync(dto, createdByUserId: 1));
    }

    [Fact]
    public async Task CreateCategoryAsync_NewName_CreatesCategory()
    {
        // Arrange
        var service = CreateService([], [], out var dbContextMock);

        // Act
        var result = await service.CreateCategoryAsync("Backend");

        // Assert
        Assert.Equal("Backend", result.Name);
        Assert.False(result.IsDefault);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateCategoryAsync_DuplicateName_ThrowsArgumentException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out var dbContextMock);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateCategoryAsync("backend"));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteCategoryAsync_NotFound_ReturnsFalse()
    {
        // Arrange
        var service = CreateService([], [], out var dbContextMock);

        // Act
        var result = await service.DeleteCategoryAsync(999);

        // Assert
        Assert.False(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteCategoryAsync_DefaultCategory_ThrowsCategoryProtectedException()
    {
        // Arrange
        var category = Category.Create("Common", isDefault: true);
        var service = CreateService([], [category], out var dbContextMock);

        // Act & Assert
        await Assert.ThrowsAsync<CategoryProtectedException>(() => service.DeleteCategoryAsync(category.Id));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteCategoryAsync_CategoryInUse_ThrowsInvalidOperationException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var service = CreateService([course], [category], out var dbContextMock);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCategoryAsync(category.Id));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteCategoryAsync_UnusedNonDefaultCategory_RemovesCategory()
    {
        // Arrange
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out var dbContextMock);

        // Act
        var result = await service.DeleteCategoryAsync(category.Id);

        // Assert
        Assert.True(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddChapterAsync_Owner_Succeeds()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.AddChapterAsync(course.Id, "Chapter 1", actingUserId: 1, isAdmin: false);

        // Assert
        Assert.NotNull(result);
        Assert.Single(result!.Chapters);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddChapterAsync_NonOwnerNonAdmin_ThrowsCourseAuthorizationException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var service = CreateService([course], [category], out var dbContextMock);

        // Act & Assert
        await Assert.ThrowsAsync<CourseAuthorizationException>(
            () => service.AddChapterAsync(course.Id, "Chapter 1", actingUserId: 2, isAdmin: false));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddChapterAsync_Admin_SucceedsOnAnyCourse()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var service = CreateService([course], [category], out _);

        // Act
        var result = await service.AddChapterAsync(course.Id, "Chapter 1", actingUserId: 999, isAdmin: true);

        // Assert
        Assert.NotNull(result);
        Assert.Single(result!.Chapters);
    }

    [Fact]
    public async Task AddChapterAsync_CourseNotFound_ReturnsNull()
    {
        // Arrange
        var service = CreateService([], [], out var dbContextMock);

        // Act
        var result = await service.AddChapterAsync(999, "Chapter 1", actingUserId: 1, isAdmin: false);

        // Assert
        Assert.Null(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PublishCourseAsync_NoChapters_ThrowsInvalidOperationException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var service = CreateService([course], [category], out _);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.PublishCourseAsync(course.Id, actingUserId: 1, isAdmin: false));
    }

    [Fact]
    public async Task ListCoursesAsync_Admin_ReturnsAll()
    {
        // Arrange
        var category = Category.Create("Backend");
        var courses = new List<DomainCourse>
        {
            DomainCourse.Create("Course 1", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow),
            DomainCourse.Create("Course 2", "Short", "Description", category, createdByUserId: 2, DateTime.UtcNow),
        };
        var service = CreateService(courses, [category], out _);

        // Act
        var result = await service.ListCoursesAsync(page: 1, pageSize: 10, actingUserId: 1, isAdmin: true);

        // Assert
        Assert.Equal(2, result.TotalCount);
    }

    [Fact]
    public async Task ListCoursesAsync_CourseCreator_ReturnsOwnedOnly()
    {
        // Arrange
        var category = Category.Create("Backend");
        var courses = new List<DomainCourse>
        {
            DomainCourse.Create("Course 1", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow),
            DomainCourse.Create("Course 2", "Short", "Description", category, createdByUserId: 2, DateTime.UtcNow),
        };
        var service = CreateService(courses, [category], out _);

        // Act
        var result = await service.ListCoursesAsync(page: 1, pageSize: 10, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.Equal(1, result.TotalCount);
        Assert.Equal("Course 1", result.Items[0].Title);
    }

    [Fact]
    public async Task MoveLessonAsync_UnknownLesson_ReturnsNull()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.MoveLessonAsync(course.Id, chapter.Id, lessonId: 999, MoveDirection.Up, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.Null(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveLessonAsync_RemovesAndReturnsUpdatedDetail()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.RemoveLessonAsync(course.Id, chapter.Id, lesson.Id, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result!.Chapters.Single().Lessons);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveChapterAsync_RemovesChapterWithLessonsAndReturnsUpdatedDetail()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        chapter.AddLesson("Lesson 1");
        chapter.AddLesson("Lesson 2");
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.RemoveChapterAsync(course.Id, chapter.Id, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result!.Chapters);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveChapterAsync_Admin_RemovesFromAnotherUsersCourse()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.RemoveChapterAsync(course.Id, chapter.Id, actingUserId: 2, isAdmin: true);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result!.Chapters);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveChapterAsync_NonOwner_ThrowsAndDoesNotSave()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var service = CreateService([course], [category], out var dbContextMock);

        // Act & Assert
        await Assert.ThrowsAsync<CourseAuthorizationException>(() =>
            service.RemoveChapterAsync(course.Id, chapter.Id, actingUserId: 2, isAdmin: false));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveChapterAsync_UnknownChapter_ReturnsNull()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        course.AddChapter("Chapter 1");
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.RemoveChapterAsync(course.Id, chapterId: 999, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.Null(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_Owner_ReplacesAllParts()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var storageObject = StorageObject.Create(StorageObjectType.Image, "images/a.png", "image/png", 100, 1, DateTime.UtcNow);
        var service = CreateService([course], [category], [storageObject], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto>
        {
            new() { PartType = LessonPartType.Text, Html = "<p>Intro</p>" },
            new() { PartType = LessonPartType.Image, StorageObjectId = storageObject.Id },
        };

        // Act
        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.NotNull(result);
        var resultParts = result!.Chapters.Single().Lessons.Single().Parts;
        Assert.Equal(2, resultParts.Count);
        Assert.Equal(LessonPartType.Text, resultParts[0].PartType);
        Assert.Equal(LessonPartType.Image, resultParts[1].PartType);
        Assert.Equal("images/a.png", resultParts[1].StorageObjectKey);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_Owner_ReplacesCardGrid()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto>
        {
            new()
            {
                PartType = LessonPartType.Cards,
                Cards =
                [
                    new LessonCardInputDto { Title = "Focus", Description = "One thing at a time" },
                    new LessonCardInputDto { Title = "Flow", Description = "Remove waiting" },
                ],
            },
        };

        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false);

        Assert.NotNull(result);
        var cards = result!.Chapters.Single().Lessons.Single().Parts.Single().Cards;
        Assert.Equal(["Focus", "Flow"], cards.Select(c => c.Title));
        Assert.Equal(["One thing at a time", "Remove waiting"], cards.Select(c => c.Description));
        Assert.Equal([1, 2], cards.Select(c => c.SortOrder));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_Owner_ReplacesTabs()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto>
        {
            new()
            {
                PartType = LessonPartType.Tabs,
                Tabs =
                [
                    new LessonTabInputDto { Title = "Overview", Text = "One thing at a time" },
                    new LessonTabInputDto { Title = "Details", Text = "The rest" },
                ],
            },
        };

        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false);

        Assert.NotNull(result);
        var tabs = result!.Chapters.Single().Lessons.Single().Parts.Single().Tabs;
        Assert.Equal(["Overview", "Details"], tabs.Select(t => t.Title));
        Assert.Equal(["One thing at a time", "The rest"], tabs.Select(t => t.Text));
        Assert.Equal([1, 2], tabs.Select(t => t.SortOrder));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_NotOwnerNotAdmin_ThrowsCourseAuthorizationException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto> { new() { PartType = LessonPartType.Text, Html = "<p>Intro</p>" } };

        // Act & Assert
        await Assert.ThrowsAsync<CourseAuthorizationException>(
            () => service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 2, isAdmin: false));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_Admin_Succeeds()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out _);
        var parts = new List<ReplaceLessonPartInputDto> { new() { PartType = LessonPartType.Text, Html = "<p>Intro</p>" } };

        // Act
        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 999, isAdmin: true);

        // Assert
        Assert.NotNull(result);
        Assert.Single(result!.Chapters.Single().Lessons.Single().Parts);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_CourseNotFound_ReturnsNull()
    {
        // Arrange
        var service = CreateService([], [], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto> { new() { PartType = LessonPartType.Text, Html = "<p>Intro</p>" } };

        // Act
        var result = await service.ReplaceLessonPartsAsync(999, 1, 1, parts, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.Null(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_LessonNotFound_ReturnsNull()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var service = CreateService([course], [category], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto> { new() { PartType = LessonPartType.Text, Html = "<p>Intro</p>" } };

        // Act
        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, 999, parts, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.Null(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_UnresolvableStorageObjectId_ThrowsArgumentException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto> { new() { PartType = LessonPartType.Image, StorageObjectId = 999 } };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_FilesPart_ResolvesFileStorageObjects()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var storageObjectA = StorageObject.Create(StorageObjectType.File, "files/a.pdf", "application/pdf", 100, 1, DateTime.UtcNow);
        var storageObjectB = StorageObject.Create(StorageObjectType.File, "files/b.zip", "application/zip", 200, 1, DateTime.UtcNow);
        EntityIdSetter.SetId(storageObjectA, 1);
        EntityIdSetter.SetId(storageObjectB, 2);
        var service = CreateService([course], [category], [storageObjectA, storageObjectB], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto>
        {
            new()
            {
                PartType = LessonPartType.Files,
                Files =
                [
                    new LessonPartFileInputDto { FileName = "a.pdf", StorageObjectId = storageObjectA.Id },
                    new LessonPartFileInputDto { FileName = "b.zip", StorageObjectId = storageObjectB.Id },
                ],
            },
        };

        // Act
        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false);

        // Assert
        Assert.NotNull(result);
        var resultPart = result!.Chapters.Single().Lessons.Single().Parts.Single();
        Assert.Equal(LessonPartType.Files, resultPart.PartType);
        Assert.Equal(2, resultPart.Files.Count);
        Assert.Equal("a.pdf", resultPart.Files[0].FileName);
        Assert.Equal("files/a.pdf", resultPart.Files[0].StorageObjectKey);
        Assert.Equal("b.zip", resultPart.Files[1].FileName);
        Assert.Equal("files/b.zip", resultPart.Files[1].StorageObjectKey);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_FilesPartUnresolvableStorageObjectId_ThrowsArgumentException()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out var dbContextMock);
        var parts = new List<ReplaceLessonPartInputDto>
        {
            new()
            {
                PartType = LessonPartType.Files,
                Files = [new LessonPartFileInputDto { FileName = "a.pdf", StorageObjectId = 999 }],
            },
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_CalledTwice_DiscardsPreviousParts()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out _);
        await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Text, Html = "<p>First</p>" }], actingUserId: 1, isAdmin: false);

        // Act
        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Text, Html = "<p>Second</p>" }], actingUserId: 1, isAdmin: false);

        // Assert
        var resultParts = result!.Chapters.Single().Lessons.Single().Parts;
        Assert.Single(resultParts);
        Assert.Equal("<p>Second</p>", resultParts[0].Html);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_AnotherAuthorsUpload_IsReportedAsNotFound()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var foreign = StorageObject.Create(StorageObjectType.Video, "videos/b.mp4", "video/mp4", 100, createdByUserId: 2, DateTime.UtcNow);
        EntityIdSetter.SetId(foreign, 7);
        var service = CreateService([course], [category], [foreign], out var dbContextMock);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Video, StorageObjectId = 7 }], actingUserId: 1, isAdmin: false));

        Assert.StartsWith("Storage object 7 not found.", ex.Message);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_AnotherAuthorsUploadInFiles_IsReportedAsNotFound()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var foreign = StorageObject.Create(StorageObjectType.File, "files/b.pdf", "application/pdf", 100, createdByUserId: 2, DateTime.UtcNow);
        EntityIdSetter.SetId(foreign, 7);
        var service = CreateService([course], [category], [foreign], out _);

        await Assert.ThrowsAsync<ArgumentException>(() => service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Files, Files = [new LessonPartFileInputDto { FileName = "b.pdf", StorageObjectId = 7 }] }],
            actingUserId: 1, isAdmin: false));
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_MediaTheCourseAlreadyUses_IsAcceptedWhoeverUploadedIt()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var adminUpload = StorageObject.Create(StorageObjectType.Video, "videos/b.mp4", "video/mp4", 100, createdByUserId: 99, DateTime.UtcNow);
        EntityIdSetter.SetId(adminUpload, 7);
        lesson.ReplaceParts([new LessonPartInput(LessonPartType.Video, null, adminUpload)]);
        var service = CreateService([course], [category], [adminUpload], out _);

        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Text, Html = "<p>Intro</p>" }, new() { PartType = LessonPartType.Video, StorageObjectId = 7 }],
            actingUserId: 1, isAdmin: false);

        Assert.Equal(2, result!.Chapters.Single().Lessons.Single().Parts.Count);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_Admin_MayUseAnyUpload()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var foreign = StorageObject.Create(StorageObjectType.Video, "videos/b.mp4", "video/mp4", 100, createdByUserId: 2, DateTime.UtcNow);
        EntityIdSetter.SetId(foreign, 7);
        var service = CreateService([course], [category], [foreign], out _);

        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Video, StorageObjectId = 7 }], actingUserId: 999, isAdmin: true);

        Assert.Single(result!.Chapters.Single().Lessons.Single().Parts);
    }

    [Fact]
    public async Task AddLessonWithPartsAsync_SavesTheLessonAndItsPartsOnce()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        chapter.AddLesson("Existing");
        var service = CreateService([course], [category], out var dbContextMock);

        var result = await service.AddLessonWithPartsAsync(course.Id, chapter.Id, new AddLessonDto { Title = "New" },
            [new() { PartType = LessonPartType.Text, Html = "<p>Body</p>" }], actingUserId: 1, isAdmin: false);

        Assert.NotNull(result);
        var added = result!.Course.Chapters.Single().Lessons.Single(l => l.Title == "New");
        Assert.Equal(result.LessonId, added.Id);
        Assert.Equal("<p>Body</p>", Assert.Single(added.Parts).Html);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddLessonWithPartsAsync_RejectedPart_SavesNothing()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var service = CreateService([course], [category], out var dbContextMock);

        await Assert.ThrowsAnyAsync<Exception>(() => service.AddLessonWithPartsAsync(course.Id, chapter.Id, new AddLessonDto { Title = "New" },
            [new() { PartType = LessonPartType.Tabs, Tabs = [new LessonTabInputDto { Title = "Only", Text = "one" }] }], actingUserId: 1, isAdmin: false));

        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddLessonWithPartsAsync_ChapterNotFound_ReturnsNull()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var service = CreateService([course], [category], out var dbContextMock);

        var result = await service.AddLessonWithPartsAsync(course.Id, 999, new AddLessonDto { Title = "New" }, [], actingUserId: 1, isAdmin: false);

        Assert.Null(result);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AppendLessonPartsAsync_KeepsTheCurrentPartsAndAddsTheNewOnesAfterThem()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        lesson.ReplaceParts([new LessonPartInput(LessonPartType.Text, "<p>First</p>", null)]);
        var service = CreateService([course], [category], out var dbContextMock);

        var result = await service.AppendLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Text, Html = "<p>Second</p>" }], actingUserId: 1, isAdmin: false);

        Assert.Equal(["<p>First</p>", "<p>Second</p>"], result!.Chapters.Single().Lessons.Single().Parts.Select(p => p.Html));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AppendLessonPartsAsync_NotOwnerNotAdmin_ThrowsCourseAuthorizationException()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var service = CreateService([course], [category], out _);

        await Assert.ThrowsAsync<CourseAuthorizationException>(() => service.AppendLessonPartsAsync(course.Id, chapter.Id, lesson.Id,
            [new() { PartType = LessonPartType.Text, Html = "<p>x</p>" }], actingUserId: 2, isAdmin: false));
    }

    [Fact]
    public async Task UpdateLessonAsync_NullContent_KeepsTheCurrentContent()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("Title", "Short", "Description", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1", "<p>Saved by the editor</p>");
        var service = CreateService([course], [category], out _);

        var result = await service.UpdateLessonAsync(course.Id, chapter.Id, lesson.Id,
            new UpdateLessonDto { Title = "Renamed", Content = null, IncludeInPreview = true }, actingUserId: 1, isAdmin: false);

        var updated = result!.Chapters.Single().Lessons.Single();
        Assert.Equal(("Renamed", "<p>Saved by the editor</p>", true), (updated.Title, updated.Content, updated.IncludeInPreview));
    }

    [Fact]
    public async Task CreateCourseAsync_SanitizesDescriptionBeforePersisting()
    {
        var category = Category.Create("Backend");
        var (service, sanitizer) = CreateSanitizingService([], [category], out _);
        sanitizer.Setup(s => s.Sanitize("<p>hi</p><script>x</script>")).Returns("<p>hi</p>");
        var dto = new CreateCourseDto { Title = "T", ShortIntroduction = "S", Description = "<p>hi</p><script>x</script>", CategoryId = category.Id };

        var result = await service.CreateCourseAsync(dto, createdByUserId: 1);

        sanitizer.Verify(s => s.Sanitize("<p>hi</p><script>x</script>"), Times.Once);
        Assert.Equal("<p>hi</p>", result.Description);
    }

    [Fact]
    public async Task AddLessonAsync_SanitizesContentBeforePersisting()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("T", "S", "D", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var (service, sanitizer) = CreateSanitizingService([course], [category], out _);
        sanitizer.Setup(s => s.Sanitize("<p>dirty</p>")).Returns("<p>clean</p>");

        var result = await service.AddLessonAsync(course.Id, chapter.Id,
            new AddLessonDto { Title = "L", Content = "<p>dirty</p>" }, actingUserId: 1, isAdmin: false);

        sanitizer.Verify(s => s.Sanitize("<p>dirty</p>"), Times.Once);
        Assert.Equal("<p>clean</p>", result!.Chapters.Single().Lessons.Single().Content);
    }

    [Fact]
    public async Task ReplaceLessonPartsAsync_SanitizesTextPartHtmlOnly()
    {
        var category = Category.Create("Backend");
        var course = DomainCourse.Create("T", "S", "D", category, createdByUserId: 1, DateTime.UtcNow);
        var chapter = course.AddChapter("Chapter 1");
        var lesson = chapter.AddLesson("Lesson 1");
        var storageObject = StorageObject.Create(StorageObjectType.Image, "images/a.png", "image/png", 100, 1, DateTime.UtcNow);
        var (service, sanitizer) = CreateSanitizingService([course], [category], [storageObject], out _);
        sanitizer.Setup(s => s.Sanitize("<p>x</p><script>y</script>")).Returns("<p>x</p>");
        var parts = new List<ReplaceLessonPartInputDto>
        {
            new() { PartType = LessonPartType.Text, Html = "<p>x</p><script>y</script>" },
            new() { PartType = LessonPartType.Image, StorageObjectId = storageObject.Id },
        };

        var result = await service.ReplaceLessonPartsAsync(course.Id, chapter.Id, lesson.Id, parts, actingUserId: 1, isAdmin: false);

        sanitizer.Verify(s => s.Sanitize("<p>x</p><script>y</script>"), Times.Once);
        sanitizer.Verify(s => s.Sanitize(null), Times.Never); // image part carries no Html
        Assert.Equal("<p>x</p>", result!.Chapters.Single().Lessons.Single().Parts[0].Html);
    }

    private static (CourseService Service, Mock<IHtmlSanitizer> Sanitizer) CreateSanitizingService(
        IReadOnlyCollection<DomainCourse> courses,
        IReadOnlyCollection<Category> categories,
        out Mock<IAppDbContext> dbContextMock) =>
        CreateSanitizingService(courses, categories, [], out dbContextMock);

    private static (CourseService Service, Mock<IHtmlSanitizer> Sanitizer) CreateSanitizingService(
        IReadOnlyCollection<DomainCourse> courses,
        IReadOnlyCollection<Category> categories,
        IReadOnlyCollection<StorageObject> storageObjects,
        out Mock<IAppDbContext> dbContextMock)
    {
        dbContextMock = new Mock<IAppDbContext>();
        dbContextMock.SetupGet(c => c.Courses).Returns(courses.ToList().BuildMockDbSet().Object);
        dbContextMock.SetupGet(c => c.Categories).Returns(categories.ToList().BuildMockDbSet().Object);
        dbContextMock.SetupGet(c => c.StorageObjects).Returns(storageObjects.ToList().BuildMockDbSet().Object);
        dbContextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var sanitizer = new Mock<IHtmlSanitizer>();
        sanitizer.Setup(s => s.Sanitize(It.IsAny<string?>())).Returns((string? html) => html ?? string.Empty);

        var service = new CourseService(NullLogger<CourseService>.Instance, dbContextMock.Object, TimeProvider.System, sanitizer.Object, Mock.Of<IEnrollmentNotifier>(), Mock.Of<ICourseChangeTracker>());
        return (service, sanitizer);
    }

    private static CourseService CreateServiceForDeletion(
        IReadOnlyCollection<DomainCourse> courses,
        IReadOnlyCollection<DomainEnrollment> enrollments,
        IReadOnlyCollection<PromoCode> promoCodes,
        IReadOnlyCollection<PaymentOrder> paymentOrders,
        out Mock<IAppDbContext> dbContextMock)
    {
        dbContextMock = new Mock<IAppDbContext>();
        dbContextMock.SetupGet(c => c.Courses).Returns(courses.ToList().BuildMockDbSet().Object);
        dbContextMock.SetupGet(c => c.Enrollments).Returns(enrollments.ToList().BuildMockDbSet().Object);
        dbContextMock.SetupGet(c => c.PromoCodes).Returns(promoCodes.ToList().BuildMockDbSet().Object);
        dbContextMock.SetupGet(c => c.PaymentOrders).Returns(paymentOrders.ToList().BuildMockDbSet().Object);
        dbContextMock.SetupGet(c => c.StorageObjects).Returns(new List<StorageObject>().BuildMockDbSet().Object);
        dbContextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return new CourseService(NullLogger<CourseService>.Instance, dbContextMock.Object, TimeProvider.System, CreateSanitizerMock().Object, Mock.Of<IEnrollmentNotifier>(), Mock.Of<ICourseChangeTracker>());
    }

    private static DomainEnrollment CreateEnrollment(int id, int courseId, int userId, EnrollmentStatus status, decimal pricePaid)
    {
        var enrollment = DomainEnrollment.Create(courseId, userId, DateTime.UtcNow, status, pricePaid);
        EntityIdSetter.SetId(enrollment, id);
        return enrollment;
    }

    [Fact]
    public async Task DeleteCourseAsync_MissingCourse_ReturnsNull()
    {
        var service = CreateServiceForDeletion([], [], [], [], out _);

        Assert.Null(await service.DeleteCourseAsync(courseId: 42, actingUserId: 1, force: false));
    }

    [Fact]
    public async Task DeleteCourseAsync_PaidEnrollmentWithoutForce_ThrowsBlocked()
    {
        // Arrange
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var paid = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.Active, pricePaid: 1990m);
        var service = CreateServiceForDeletion([course], [paid], [], [], out var dbContextMock);

        // Act & Assert
        await Assert.ThrowsAsync<CourseDeletionBlockedException>(
            () => service.DeleteCourseAsync(course.Id, actingUserId: 1, force: false));

        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteCourseAsync_PaidEnrollmentWithForce_Deletes()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var paid = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.Active, pricePaid: 1990m);
        var service = CreateServiceForDeletion([course], [paid], [], [], out var dbContextMock);

        var result = await service.DeleteCourseAsync(course.Id, actingUserId: 1, force: true);

        Assert.NotNull(result);
        Assert.Equal(1, result!.RemovedEnrollmentCount);
        Assert.Equal(1, result.PaidEnrollmentCount);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // A PendingPayment row carries the course price but no money has actually moved, so it must
    // not trip the paid-enrollment guard.
    [Fact]
    public async Task DeleteCourseAsync_PendingPaymentEnrollment_DoesNotCountAsPaid()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var pending = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.PendingPayment, pricePaid: 1990m);
        var service = CreateServiceForDeletion([course], [pending], [], [], out var dbContextMock);

        var result = await service.DeleteCourseAsync(course.Id, actingUserId: 1, force: false);

        Assert.NotNull(result);
        Assert.Equal(0, result!.PaidEnrollmentCount);
        Assert.Equal(1, result.RemovedEnrollmentCount);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // Free Active enrollments have PricePaid == 0 and must not block the delete either.
    [Fact]
    public async Task DeleteCourseAsync_FreeEnrollments_DeletesWithoutForce()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var free = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.Active, pricePaid: 0m);
        var service = CreateServiceForDeletion([course], [free], [], [], out _);

        var result = await service.DeleteCourseAsync(course.Id, actingUserId: 1, force: false);

        Assert.NotNull(result);
        Assert.Equal(0, result!.PaidEnrollmentCount);
    }

    [Fact]
    public async Task RemoveEnrollmentAsync_PaidEnrollment_ReportsWasPaid()
    {
        var paid = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.Active, pricePaid: 1990m);
        var service = CreateServiceForDeletion([], [paid], [], [], out var dbContextMock);

        var result = await service.RemoveEnrollmentAsync(courseId: 1, enrollmentId: 10, actingUserId: 1);

        Assert.NotNull(result);
        Assert.True(result!.WasPaid);
        Assert.Equal(1990m, result.PricePaid);
        Assert.Equal(7, result.UserId);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveEnrollmentAsync_FreeEnrollment_ReportsNotPaid()
    {
        var free = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.Active, pricePaid: 0m);
        var service = CreateServiceForDeletion([], [free], [], [], out _);

        var result = await service.RemoveEnrollmentAsync(courseId: 1, enrollmentId: 10, actingUserId: 1);

        Assert.NotNull(result);
        Assert.False(result!.WasPaid);
    }

    // The enrollment id alone is not enough — it must belong to the course in the route, or an
    // admin could unenroll a student from a course they were not looking at.
    [Fact]
    public async Task RemoveEnrollmentAsync_EnrollmentOnAnotherCourse_ReturnsNull()
    {
        var other = CreateEnrollment(id: 10, courseId: 99, userId: 7, EnrollmentStatus.Active, pricePaid: 0m);
        var service = CreateServiceForDeletion([], [other], [], [], out var dbContextMock);

        Assert.Null(await service.RemoveEnrollmentAsync(courseId: 1, enrollmentId: 10, actingUserId: 1));
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListCourseEnrollmentsAsync_ReturnsProgressAgainstCourseLessonCount()
    {
        var course = CreatePublishedManagedCourse(id: 1, ownerId: 1);
        var enrollment = CreateEnrollment(id: 10, courseId: 1, userId: 7, EnrollmentStatus.Active, pricePaid: 0m);
        enrollment.CompleteLesson(1);
        var service = CreateServiceForDeletion([course], [enrollment], [], [], out _);

        var result = await service.ListCourseEnrollmentsAsync(courseId: 1, actingUserId: 1, page: 1, pageSize: 20);

        Assert.NotNull(result);
        Assert.Equal(1, result!.TotalCount);
        var item = Assert.Single(result.Items);
        Assert.Equal(7, item.UserId);
        Assert.Equal(1, item.TotalLessonCount);
        Assert.Equal(1, item.CompletedLessonCount);
        Assert.Equal(100, item.ProgressPercent);
    }

    [Fact]
    public async Task ListCourseEnrollmentsAsync_MissingCourse_ReturnsNull()
    {
        var service = CreateServiceForDeletion([], [], [], [], out _);

        Assert.Null(await service.ListCourseEnrollmentsAsync(courseId: 42, actingUserId: 1, page: 1, pageSize: 20));
    }

    [Fact]
    public async Task UnpublishCourseAsync_PublishedCourse_UnpublishesAndCountsEnrollments()
    {
        var course = CreatePublishedManagedCourse(id: 1);
        var otherCourseEnrollment = DomainEnrollment.Create(2, userId: 9, DateTime.UtcNow);
        var service = CreateServiceWithEnrollments([course],
            [DomainEnrollment.Create(1, userId: 7, DateTime.UtcNow), DomainEnrollment.Create(1, userId: 8, DateTime.UtcNow), otherCourseEnrollment],
            out var dbContextMock);

        var result = await service.UnpublishCourseAsync(course.Id, actingUserId: 42);

        Assert.Equal(2, result!.AffectedEnrollmentCount);
        Assert.False(course.IsPublished);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnpublishCourseAsync_DraftCourse_ThrowsAndDoesNotSave()
    {
        var course = CreateDraftCourse(Category.Create("Backend"));
        var service = CreateServiceWithEnrollments([course], [], out var dbContextMock);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UnpublishCourseAsync(course.Id, actingUserId: 42));

        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnpublishCourseAsync_MissingCourse_ReturnsNull()
    {
        var service = CreateServiceWithEnrollments([], [], out _);

        Assert.Null(await service.UnpublishCourseAsync(courseId: 42, actingUserId: 1));
    }

    private static DomainCourse CreateDraftCourse(Category category, int id = 1, int ownerId = 1)
    {
        var course = DomainCourse.Create("Draft", "Short", "Description", category, ownerId, DateTime.UtcNow);
        EntityIdSetter.SetId(course, id);
        return course;
    }

    private static StorageObject CreateImage(int id, string key)
    {
        var storageObject = StorageObject.Create(StorageObjectType.Image, key, "image/png", 100, 1, DateTime.UtcNow);
        EntityIdSetter.SetId(storageObject, id);
        return storageObject;
    }

    private static UpdateCourseDetailsDto CreateUpdateDto(int categoryId, CourseCoverType coverType = CourseCoverType.Color,
        CourseCoverColor? coverColor = CourseCoverColor.Forest, int? coverImageStorageObjectId = null) => new()
        {
            Title = "Renamed",
            ShortIntroduction = "New intro",
            Description = "New description",
            CategoryId = categoryId,
            PricingType = CoursePricingType.Paid,
            Price = 2500m,
            EnrollmentMode = CourseEnrollmentMode.Managed,
            CoverType = coverType,
            CoverColor = coverColor,
            CoverImageStorageObjectId = coverImageStorageObjectId,
        };

    [Fact]
    public async Task UpdateCourseDetailsAsync_Owner_UpdatesDetailsAndCover()
    {
        // Arrange
        var category = Category.Create("Backend");
        var course = CreateDraftCourse(category);
        var service = CreateService([course], [category], out var dbContextMock);

        // Act
        var result = await service.UpdateCourseDetailsAsync(course.Id, CreateUpdateDto(category.Id), actingUserId: 1, isAdmin: false);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Renamed", result!.Course.Title);
        Assert.Equal(CoursePricingType.Paid, result.Course.PricingType);
        Assert.Equal(2500m, result.Course.Price);
        Assert.Equal(CourseEnrollmentMode.Managed, result.Course.EnrollmentMode);
        Assert.Equal(CourseCoverType.Color, result.Course.CoverType);
        Assert.Equal(CourseCoverColor.Forest, result.Course.CoverColor);
        Assert.Empty(result.OrphanedStorageObjectKeys);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_MissingCourse_ReturnsNull()
    {
        var category = Category.Create("Backend");
        var service = CreateService([], [category], out _);

        Assert.Null(await service.UpdateCourseDetailsAsync(42, CreateUpdateDto(category.Id), actingUserId: 1, isAdmin: false));
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_NonOwner_ThrowsAuthorization()
    {
        var category = Category.Create("Backend");
        var course = CreateDraftCourse(category, ownerId: 1);
        var service = CreateService([course], [category], out var dbContextMock);

        await Assert.ThrowsAsync<CourseAuthorizationException>(
            () => service.UpdateCourseDetailsAsync(course.Id, CreateUpdateDto(category.Id), actingUserId: 99, isAdmin: false));

        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_AdminOnOthersDraft_Succeeds()
    {
        var category = Category.Create("Backend");
        var course = CreateDraftCourse(category, ownerId: 1);
        var service = CreateService([course], [category], out _);

        var result = await service.UpdateCourseDetailsAsync(course.Id, CreateUpdateDto(category.Id), actingUserId: 42, isAdmin: true);

        Assert.Equal("Renamed", result!.Course.Title);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_PublishedCourse_ThrowsAndDoesNotSave()
    {
        var category = Category.Create("Backend");
        var course = CreateDraftCourse(category);
        EntityIdSetter.SetId(course.AddChapter("Chapter 1").AddLesson("Lesson 1"), 1);
        course.Publish();
        var service = CreateService([course], [category], out var dbContextMock);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdateCourseDetailsAsync(course.Id, CreateUpdateDto(category.Id), actingUserId: 1, isAdmin: true));

        Assert.Equal("Draft", course.Title);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_UnknownCategory_ThrowsArgumentException()
    {
        var category = Category.Create("Backend");
        var course = CreateDraftCourse(category);
        var service = CreateService([course], [category], out _);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.UpdateCourseDetailsAsync(course.Id, CreateUpdateDto(categoryId: 999), actingUserId: 1, isAdmin: false));
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_ReplacedImage_RemovesOldStorageObjectAndReportsKey()
    {
        var category = Category.Create("Backend");
        var oldImage = CreateImage(10, "images/old.png");
        var newImage = CreateImage(11, "images/new.png");
        var course = CreateDraftCourse(category);
        course.SetImageCover(oldImage);
        var service = CreateService([course], [category], [oldImage, newImage], out var dbContextMock);

        var result = await service.UpdateCourseDetailsAsync(course.Id,
            CreateUpdateDto(category.Id, CourseCoverType.Image, null, coverImageStorageObjectId: 11), actingUserId: 1, isAdmin: false);

        Assert.Equal("images/new.png", result!.Course.CoverImageKey);
        Assert.Equal(["images/old.png"], result.OrphanedStorageObjectKeys);
        Mock.Get(dbContextMock.Object.StorageObjects).Verify(s => s.Remove(oldImage), Times.Once);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_ImageWithoutNewId_KeepsCurrentImage()
    {
        var category = Category.Create("Backend");
        var image = CreateImage(10, "images/current.png");
        var course = CreateDraftCourse(category);
        course.SetImageCover(image);
        var service = CreateService([course], [category], [image], out var dbContextMock);

        var result = await service.UpdateCourseDetailsAsync(course.Id,
            CreateUpdateDto(category.Id, CourseCoverType.Image, null, coverImageStorageObjectId: null), actingUserId: 1, isAdmin: false);

        Assert.Equal("images/current.png", result!.Course.CoverImageKey);
        Assert.Empty(result.OrphanedStorageObjectKeys);
        Mock.Get(dbContextMock.Object.StorageObjects).Verify(s => s.Remove(It.IsAny<StorageObject>()), Times.Never);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_ImageToColor_ReportsOrphanedImage()
    {
        var category = Category.Create("Backend");
        var image = CreateImage(10, "images/current.png");
        var course = CreateDraftCourse(category);
        course.SetImageCover(image);
        var service = CreateService([course], [category], [image], out _);

        var result = await service.UpdateCourseDetailsAsync(course.Id, CreateUpdateDto(category.Id), actingUserId: 1, isAdmin: false);

        Assert.Equal(CourseCoverType.Color, result!.Course.CoverType);
        Assert.Equal(["images/current.png"], result.OrphanedStorageObjectKeys);
    }

    [Fact]
    public async Task UpdateCourseDetailsAsync_ImageWithoutIdOnColorCourse_ThrowsArgumentException()
    {
        var category = Category.Create("Backend");
        var course = CreateDraftCourse(category);
        course.SetColorCover(CourseCoverColor.Coral);
        var service = CreateService([course], [category], out _);

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateCourseDetailsAsync(course.Id,
            CreateUpdateDto(category.Id, CourseCoverType.Image, null, coverImageStorageObjectId: null), actingUserId: 1, isAdmin: false));
    }

    [Fact]
    public async Task ImportCourseAsync_UnknownCategory_ThrowsArgumentException()
    {
        var service = CreateService([], [], out _);
        var dto = new ImportCourseDto
        {
            Title = "Imported",
            ShortIntroduction = "Short",
            Description = "Description",
            CategoryId = 999,
            Chapters = [],
        };

        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportCourseAsync(dto, createdByUserId: 1));
    }

    [Fact]
    public async Task ImportCourseAsync_ValidOutline_PersistsDraftWithSanitizedTextPart()
    {
        var category = Category.Create("Backend");
        EntityIdSetter.SetId(category, 4);
        var sanitizer = new Mock<IHtmlSanitizer>();
        sanitizer.Setup(s => s.Sanitize(It.IsAny<string?>())).Returns((string? html) =>
            string.IsNullOrWhiteSpace(html) ? string.Empty : "safe:" + html);
        var tracker = new Mock<ICourseChangeTracker>();
        var service = CreateService([], [category], [], out var dbContextMock, sanitizer, tracker);
        var dto = new ImportCourseDto
        {
            Title = "Safety",
            ShortIntroduction = "Stay safe",
            Description = "Description",
            CategoryId = category.Id,
            PricingType = CoursePricingType.Paid,
            Price = 990m,
            EnrollmentMode = CourseEnrollmentMode.Managed,
            CoverType = CourseCoverType.Color,
            CoverColor = CourseCoverColor.Ocean,
            Chapters =
            [
                new ImportChapterDto
                {
                    Title = "Start",
                    Lessons =
                    [
                        new ImportLessonDto { Title = "Welcome", Html = "<p>Hello</p>" },
                        new ImportLessonDto { Title = "Empty", Html = "   " },
                    ],
                },
            ],
        };

        var result = await service.ImportCourseAsync(dto, createdByUserId: 7);

        Assert.Equal("Safety", result.Title);
        Assert.Equal("Stay safe", result.ShortIntroduction);
        Assert.Equal("safe:Description", result.Description);
        Assert.False(result.IsPublished);
        Assert.Equal(CoursePricingType.Paid, result.PricingType);
        Assert.Equal(990m, result.Price);
        Assert.Equal(CourseEnrollmentMode.Managed, result.EnrollmentMode);
        Assert.Equal(CourseCoverType.Color, result.CoverType);
        Assert.Equal(CourseCoverColor.Ocean, result.CoverColor);
        Assert.Equal(7, result.CreatedByUserId);
        var chapter = Assert.Single(result.Chapters);
        Assert.Equal("Start", chapter.Title);
        Assert.Equal(2, chapter.Lessons.Count);
        var welcome = chapter.Lessons[0];
        Assert.Equal("Welcome", welcome.Title);
        Assert.Equal(string.Empty, welcome.Content);
        var part = Assert.Single(welcome.Parts);
        Assert.Equal(LessonPartType.Text, part.PartType);
        Assert.Equal("safe:<p>Hello</p>", part.Html);
        Assert.Empty(chapter.Lessons[1].Parts);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        tracker.Verify(t => t.TrackLessonChangeAsync(
            It.IsAny<DomainCourse>(), It.IsAny<Lesson>(), It.IsAny<CourseContentChangeKind>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportCourseAsync_DescriptionSanitizedAway_UsesTitle()
    {
        var category = Category.Create("Backend");
        EntityIdSetter.SetId(category, 4);
        var sanitizer = new Mock<IHtmlSanitizer>();
        sanitizer.Setup(s => s.Sanitize(It.IsAny<string?>())).Returns((string? html) =>
            html is not null && html.Contains("script", StringComparison.Ordinal) ? string.Empty : html ?? string.Empty);
        var service = CreateService([], [category], [], out _, sanitizer);
        var dto = new ImportCourseDto
        {
            Title = "Safety",
            ShortIntroduction = "Stay safe",
            Description = "<script></script>",
            CategoryId = category.Id,
            Chapters = [new ImportChapterDto { Title = "Start", Lessons = [new ImportLessonDto { Title = "Welcome" }] }],
        };

        var result = await service.ImportCourseAsync(dto, createdByUserId: 1);

        Assert.Equal("Safety", result.Description);
        Assert.Empty(Assert.Single(Assert.Single(result.Chapters).Lessons).Parts);
    }

    [Fact]
    public async Task ImportCourseAsync_DescriptionSanitizedAway_StoresTheHtmlEncodedTitle()
    {
        var category = Category.Create("Backend");
        EntityIdSetter.SetId(category, 4);
        var sanitizer = new Mock<IHtmlSanitizer>();
        sanitizer.Setup(s => s.Sanitize(It.IsAny<string?>())).Returns(string.Empty);
        var service = CreateService([], [category], [], out _, sanitizer);
        var dto = new ImportCourseDto
        {
            Title = "<img src=x onerror=alert(1)> & \"Safety\"",
            ShortIntroduction = "Stay safe",
            Description = "<script></script>",
            CategoryId = category.Id,
            Chapters = [new ImportChapterDto { Title = "Start", Lessons = [new ImportLessonDto { Title = "Welcome" }] }],
        };

        var result = await service.ImportCourseAsync(dto, createdByUserId: 1);

        // The description is rich HTML, so a title used as the fallback is text, not markup.
        Assert.Equal("&lt;img src=x onerror=alert(1)&gt; &amp; &quot;Safety&quot;", result.Description);
    }

    [Fact]
    public async Task ImportCourseAsync_SanitizedHtmlOverReplyBudget_ThrowsBeforeSaving()
    {
        var category = Category.Create("Backend");
        EntityIdSetter.SetId(category, 4);

        // Sanitizing can grow markup (every link gains target and rel), so the budget is checked on
        // its output: this lesson is a few bytes raw and over the budget once sanitized.
        var oversized = new string('a', (int)ScormPackageLimits.MaxImportedHtmlBytes + 1);
        var sanitizer = new Mock<IHtmlSanitizer>();
        sanitizer.Setup(s => s.Sanitize(It.IsAny<string?>())).Returns((string? html) =>
            html == "<p>Links</p>" ? oversized : html ?? string.Empty);
        var service = CreateService([], [category], [], out var dbContextMock, sanitizer);
        var dto = new ImportCourseDto
        {
            Title = "Safety",
            ShortIntroduction = "Stay safe",
            Description = "Description",
            CategoryId = category.Id,
            Chapters = [new ImportChapterDto { Title = "Start", Lessons = [new ImportLessonDto { Title = "Welcome", Html = "<p>Links</p>" }] }],
        };

        var ex = await Assert.ThrowsAsync<InvalidScormPackageException>(() => service.ImportCourseAsync(dto, createdByUserId: 1));

        Assert.Contains("too large", ex.Message);
        dbContextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportCourseAsync_ImageCover_SetsImageCover()
    {
        var category = Category.Create("Backend");
        EntityIdSetter.SetId(category, 4);
        var storageObject = StorageObject.Create(StorageObjectType.Image, "images/a.png", "image/png", 100, 1, DateTime.UtcNow);
        var service = CreateService([], [category], [storageObject], out _);
        var dto = new ImportCourseDto
        {
            Title = "Safety",
            ShortIntroduction = "Stay safe",
            Description = "Description",
            CategoryId = category.Id,
            PricingType = CoursePricingType.Paid,
            Price = 1500m,
            EnrollmentMode = CourseEnrollmentMode.Open,
            CoverType = CourseCoverType.Image,
            CoverImageStorageObjectId = storageObject.Id,
            Chapters = [new ImportChapterDto { Title = "Start", Lessons = [new ImportLessonDto { Title = "Welcome", Html = "<p>Hi</p>" }] }],
        };

        var result = await service.ImportCourseAsync(dto, createdByUserId: 1);

        Assert.Equal(CoursePricingType.Paid, result.PricingType);
        Assert.Equal(1500m, result.Price);
        Assert.Equal(CourseCoverType.Image, result.CoverType);
        Assert.Equal("images/a.png", result.CoverImageKey);
        Assert.Equal("image/png", result.CoverImageContentType);
    }

    [Fact]
    public async Task ImportCourseAsync_UnknownImageCover_ThrowsArgumentException()
    {
        var category = Category.Create("Backend");
        EntityIdSetter.SetId(category, 4);
        var service = CreateService([], [category], out _);
        var dto = new ImportCourseDto
        {
            Title = "Safety",
            ShortIntroduction = "Stay safe",
            Description = "Description",
            CategoryId = category.Id,
            CoverType = CourseCoverType.Image,
            CoverImageStorageObjectId = 999,
            Chapters = [],
        };

        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportCourseAsync(dto, createdByUserId: 1));
    }
}

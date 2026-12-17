using LF.AppDomain.Entities.Course;
using LF.AppDomain.Entities.Email;
using LF.AppDomain.Entities.Groups;
using LF.AppDomain.Entities.News;
using LF.AppDomain.Entities.Payment;
using LF.AppDomain.Entities.Qna;
using LF.AppDomain.Entities.Storage;
using LF.AppDomain.Entities.User;
using LF.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace LF.Infrastructure.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<DbUser> Users { get; set; } = null!;
    public DbSet<Course> Courses { get; set; } = null!;
    public DbSet<Category> Categories { get; set; } = null!;
    public DbSet<Enrollment> Enrollments { get; set; } = null!;
    public DbSet<PromoCode> PromoCodes { get; set; } = null!;
    public DbSet<PaymentOrder> PaymentOrders { get; set; } = null!;
    public DbSet<CoursePayment> CoursePayments { get; set; } = null!;
    public DbSet<StorageObject> StorageObjects { get; set; } = null!;
    public DbSet<QuizAttempt> QuizAttempts { get; set; } = null!;
    public DbSet<NewsPost> NewsPosts { get; set; } = null!;
    public DbSet<NewsReadMarker> NewsReadMarkers { get; set; } = null!;
    public DbSet<CourseInstructor> CourseInstructors { get; set; } = null!;
    public DbSet<LessonQuestion> LessonQuestions { get; set; } = null!;
    public DbSet<LessonQuestionReadMarker> LessonQuestionReadMarkers { get; set; } = null!;
    public DbSet<EmailMessage> EmailMessages { get; set; } = null!;
    public DbSet<CourseContentChange> CourseContentChanges { get; set; } = null!;
    public DbSet<StudentGroup> StudentGroups { get; set; } = null!;
    public DbSet<Lecture> Lectures { get; set; } = null!;
    public DbSet<GroupChatMessage> GroupChatMessages { get; set; } = null!;
    public DbSet<GroupChatReadMarker> GroupChatReadMarkers { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        modelBuilder.UseOpenIddict();
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreApplication>().ToTable("LFOAuthApplications");
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreAuthorization>().ToTable("LFOAuthAuthorizations");
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreScope>().ToTable("LFOAuthScopes");
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreToken>().ToTable("LFOAuthTokens");
    }
}

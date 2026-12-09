using LF.AppDomain.Entities.Course;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LF.Infrastructure.Persistence.Configurations;

internal sealed class LessonTabConfiguration : IEntityTypeConfiguration<LessonTab>
{
    public void Configure(EntityTypeBuilder<LessonTab> builder)
    {
        builder.ToTable("LFLessonTabs");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedOnAdd();

        builder.Property(t => t.Title).IsRequired().HasMaxLength(LessonTab.MaxTitleLength);
        builder.Property(t => t.Text).IsRequired().HasMaxLength(LessonTab.MaxTextLength);
        builder.Property(t => t.SortOrder).IsRequired();
    }
}

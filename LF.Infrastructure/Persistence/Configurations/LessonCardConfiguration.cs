using LF.AppDomain.Entities.Course;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LF.Infrastructure.Persistence.Configurations;

internal sealed class LessonCardConfiguration : IEntityTypeConfiguration<LessonCard>
{
    public void Configure(EntityTypeBuilder<LessonCard> builder)
    {
        builder.ToTable("LFLessonCards");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedOnAdd();

        builder.Property(c => c.Title).IsRequired().HasMaxLength(LessonCard.MaxTitleLength);
        builder.Property(c => c.Description).IsRequired().HasMaxLength(LessonCard.MaxDescriptionLength);
        builder.Property(c => c.SortOrder).IsRequired();
    }
}

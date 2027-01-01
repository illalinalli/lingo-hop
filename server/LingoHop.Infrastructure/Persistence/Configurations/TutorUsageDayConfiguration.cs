using LingoHop.Domain.Users;
using LingoHop.Infrastructure.Tutoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class TutorUsageDayConfiguration : IEntityTypeConfiguration<TutorUsageDay>
{
    public void Configure(EntityTypeBuilder<TutorUsageDay> builder)
    {
        builder.ToTable("tutor_usage");

        builder.HasKey(usage => new { usage.UserId, usage.Day });
        builder.Property(usage => usage.UserId).HasColumnName("user_id");
        builder.Property(usage => usage.Day).HasColumnName("day");
        builder.Property(usage => usage.Seconds).HasColumnName("seconds");
        builder.Property(usage => usage.InputTokens).HasColumnName("input_tokens");
        builder.Property(usage => usage.OutputTokens).HasColumnName("output_tokens");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(usage => usage.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The app-wide limit adds up one day across all learners.
        builder.HasIndex(usage => usage.Day).HasDatabaseName("ix_tutor_usage_day");
    }
}

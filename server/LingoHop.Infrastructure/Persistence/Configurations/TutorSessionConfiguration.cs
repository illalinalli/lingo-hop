using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class TutorSessionConfiguration : IEntityTypeConfiguration<TutorSession>
{
    public void Configure(EntityTypeBuilder<TutorSession> builder)
    {
        builder.ToTable("tutor_sessions");

        builder.HasKey(session => session.Id);
        builder.Property(session => session.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(session => session.OwnerUserId).HasColumnName("owner_user_id").IsRequired();

        builder.Property(session => session.Topic)
            .HasColumnName("topic")
            .HasMaxLength(32)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(session => session.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(session => session.LastTurnAtUtc).HasColumnName("last_turn_at_utc");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(session => session.OwnerUserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The list shows a learner's conversations, most recently used first.
        builder.HasIndex(session => new { session.OwnerUserId, session.LastTurnAtUtc })
            .HasDatabaseName("ix_tutor_sessions_owner_user_id_last_turn_at_utc");

        builder.HasMany(session => session.Turns)
            .WithOne()
            .HasForeignKey(turn => turn.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(session => session.Turns)
            .HasField("_turns")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(session => session.DomainEvents);
        builder.Ignore(session => session.Transcript);
        builder.Ignore(session => session.IsFull);
    }
}

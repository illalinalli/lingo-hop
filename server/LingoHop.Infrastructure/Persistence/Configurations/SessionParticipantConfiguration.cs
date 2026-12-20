using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class SessionParticipantConfiguration : IEntityTypeConfiguration<SessionParticipant>
{
    public void Configure(EntityTypeBuilder<SessionParticipant> builder)
    {
        builder.ToTable("conversation_participants");

        // A learner joins a session once.
        builder.HasKey(participant => new { participant.SessionId, participant.UserId });

        builder.Property(participant => participant.SessionId).HasColumnName("session_id");
        builder.Property(participant => participant.UserId).HasColumnName("user_id");

        builder.Property(participant => participant.SpeakerLabel)
            .HasColumnName("speaker_label")
            .HasMaxLength(TranscriptSegment.MaxSpeakerLabelLength);

        builder.Property(participant => participant.JoinedAtUtc).HasColumnName("joined_at_utc");

        // Deleting a learner takes them out of every conversation they were in.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(participant => participant.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // "My conversations" is looked up by participant.
        builder.HasIndex(participant => participant.UserId)
            .HasDatabaseName("ix_conversation_participants_user_id");
    }
}

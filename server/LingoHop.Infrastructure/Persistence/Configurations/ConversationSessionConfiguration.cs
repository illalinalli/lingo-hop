using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class ConversationSessionConfiguration : IEntityTypeConfiguration<ConversationSession>
{
    public void Configure(EntityTypeBuilder<ConversationSession> builder)
    {
        builder.ToTable("conversation_sessions");

        builder.HasKey(session => session.Id);
        builder.Property(session => session.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(session => session.OwnerUserId).HasColumnName("owner_user_id").IsRequired();

        builder.Property(session => session.Status)
            .HasColumnName("status")
            .HasMaxLength(32)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(session => session.CreatedAtUtc).HasColumnName("created_at_utc");

        // Postgres' row version. Two uploads racing for the same Open session both pass the
        // domain check; this makes the second one's save fail instead of transcribing twice.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(session => session.OwnerUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(session => session.OwnerUserId)
            .HasDatabaseName("ix_conversation_sessions_owner_user_id");

        builder.HasMany(session => session.Participants)
            .WithOne()
            .HasForeignKey(participant => participant.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(session => session.Participants)
            .HasField("_participants")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(session => session.Segments)
            .WithOne()
            .HasForeignKey(segment => segment.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(session => session.Segments)
            .HasField("_segments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(session => session.DomainEvents);
        builder.Ignore(session => session.Transcript);
        builder.Ignore(session => session.CanAcceptRecording);
        builder.Ignore(session => session.CanStartLive);
        builder.Ignore(session => session.TranscriptEndMs);
    }
}

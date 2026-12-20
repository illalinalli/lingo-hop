using LingoHop.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class TranscriptSegmentConfiguration : IEntityTypeConfiguration<TranscriptSegment>
{
    public void Configure(EntityTypeBuilder<TranscriptSegment> builder)
    {
        builder.ToTable("transcript_segments", table => table.HasCheckConstraint(
            "ck_transcript_segments_time_range",
            "start_ms >= 0 AND end_ms >= start_ms"));

        builder.HasKey(segment => segment.Id);

        // Ids come from the domain - see CardConfiguration for why this matters.
        builder.Property(segment => segment.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(segment => segment.SessionId).HasColumnName("session_id").IsRequired();

        builder.Property(segment => segment.SpeakerLabel)
            .HasColumnName("speaker_label")
            .HasMaxLength(TranscriptSegment.MaxSpeakerLabelLength)
            .IsRequired();

        builder.Property(segment => segment.Text).HasColumnName("text").IsRequired();
        builder.Property(segment => segment.StartMs).HasColumnName("start_ms");
        builder.Property(segment => segment.EndMs).HasColumnName("end_ms");

        // The transcript is always read in spoken order.
        builder.HasIndex(segment => new { segment.SessionId, segment.StartMs })
            .HasDatabaseName("ix_transcript_segments_session_id_start_ms");
    }
}

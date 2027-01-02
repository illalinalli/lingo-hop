using LingoHop.Domain.Tutoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class TutorTurnConfiguration : IEntityTypeConfiguration<TutorTurn>
{
    public void Configure(EntityTypeBuilder<TutorTurn> builder)
    {
        builder.ToTable("tutor_turns");

        builder.HasKey(turn => turn.Id);

        // Ids come from the domain - see CardConfiguration for why this matters.
        builder.Property(turn => turn.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(turn => turn.SessionId).HasColumnName("session_id").IsRequired();
        builder.Property(turn => turn.Position).HasColumnName("position");

        builder.Property(turn => turn.Speaker)
            .HasColumnName("speaker")
            .HasMaxLength(16)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(turn => turn.Text)
            .HasColumnName("text")
            .HasMaxLength(TutorSession.MaxTurnLength)
            .IsRequired();

        builder.Property(turn => turn.WasInterrupted).HasColumnName("was_interrupted");
        builder.Property(turn => turn.SaidAtUtc).HasColumnName("said_at_utc");

        // At most three, only ever read together with their turn.
        builder.OwnsMany(turn => turn.Corrections, corrections => corrections.ToJson("corrections"));
        builder.Navigation(turn => turn.Corrections)
            .HasField("_corrections")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Also keeps the same conversation, opened twice, from adding the same turn twice.
        builder.HasIndex(turn => new { turn.SessionId, turn.Position })
            .IsUnique()
            .HasDatabaseName("ux_tutor_turns_session_id_position");
    }
}

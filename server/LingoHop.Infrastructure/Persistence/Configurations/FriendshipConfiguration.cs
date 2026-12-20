using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LingoHop.Infrastructure.Persistence.Configurations;

internal sealed class FriendshipConfiguration : IEntityTypeConfiguration<Friendship>
{
    /// <summary>
    /// Unique index over the unordered pair, so A→B and B→A cannot both exist. EF Core cannot
    /// model an expression index, so the migration creates it with raw SQL under this name.
    /// </summary>
    public const string UniquePairIndexName = "ux_friendships_user_pair";

    public void Configure(EntityTypeBuilder<Friendship> builder)
    {
        builder.ToTable("friendships", table => table.HasCheckConstraint(
            "ck_friendships_distinct_users",
            "requester_id <> addressee_id"));

        builder.HasKey(friendship => friendship.Id);
        builder.Property(friendship => friendship.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(friendship => friendship.RequesterId).HasColumnName("requester_id").IsRequired();
        builder.Property(friendship => friendship.AddresseeId).HasColumnName("addressee_id").IsRequired();

        builder.Property(friendship => friendship.Status)
            .HasColumnName("status")
            .HasMaxLength(32)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(friendship => friendship.CreatedAtUtc).HasColumnName("created_at_utc");

        // Deleting a learner removes their friendships on both sides.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(friendship => friendship.RequesterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(friendship => friendship.AddresseeId)
            .OnDelete(DeleteBehavior.Cascade);

        // "Everything involving me" is looked up from both columns.
        builder.HasIndex(friendship => new { friendship.RequesterId, friendship.AddresseeId })
            .HasDatabaseName("ix_friendships_requester_id_addressee_id");
        builder.HasIndex(friendship => friendship.AddresseeId)
            .HasDatabaseName("ix_friendships_addressee_id");

        builder.Ignore(friendship => friendship.IsAccepted);
        builder.Ignore(friendship => friendship.DomainEvents);
    }
}

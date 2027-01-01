using LingoHop.Domain.Conversations;
using LingoHop.Domain.Decks;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Study;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace LingoHop.Infrastructure.Persistence;

/// <summary>
/// EF Core mapping of the aggregates. Configuration lives in
/// <c>Persistence/Configurations</c>, one class per aggregate.
/// </summary>
public sealed class LingoHopDbContext(DbContextOptions<LingoHopDbContext> options) : DbContext(options)
{
    /// <summary>Schema all LingoHop tables live in.</summary>
    public const string Schema = "lingohop";

    public DbSet<User> Users => Set<User>();

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<StudySession> StudySessions => Set<StudySession>();

    public DbSet<Friendship> Friendships => Set<Friendship>();

    public DbSet<ConversationSession> ConversationSessions => Set<ConversationSession>();

    public DbSet<TutorSession> TutorSessions => Set<TutorSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LingoHopDbContext).Assembly);
    }
}

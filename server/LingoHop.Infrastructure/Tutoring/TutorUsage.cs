using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Tutoring;

/// <summary>
/// Keeps the counters in PostgreSQL with single statements, so two requests at the same moment
/// cannot both take a learner's last seconds. The app-wide limit is checked just before, and
/// conversations racing for the very last seconds can pass it by a few slices.
/// <para>
/// Every call has its own database context: while the learner talks, time and tokens are counted
/// beside the turns being saved, and a context can only do one thing at a time.
/// </para>
/// </summary>
internal sealed class TutorUsage(IServiceScopeFactory scopes, IOptions<TutorOptions> options) : ITutorUsage
{
    private readonly int _learnerLimit = options.Value.LearnerDailyMinutes * 60;
    private readonly int _appLimit = options.Value.AppDailyMinutes * 60;

    public TimeSpan LearnerDailyLimit => TimeSpan.FromSeconds(_learnerLimit);

    public async Task<TutorQuota> TryUseAsync(
        Guid userId,
        DateOnly day,
        TimeSpan slice,
        CancellationToken cancellationToken = default)
    {
        var seconds = (int)slice.TotalSeconds;
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 1, nameof(slice));

        await using var scope = scopes.CreateAsyncScope();
        var context = ContextOf(scope);

        // Checked first: a learner who used up their own time is told that, the clearer reason.
        if (await GetUsedAsync(context, userId, day, cancellationToken) + seconds > _learnerLimit)
        {
            return TutorQuota.LearnerLimitReached;
        }

        var appUsed = await Days(context)
            .Where(usage => usage.Day == day)
            .SumAsync(usage => usage.Seconds, cancellationToken);
        if (appUsed + seconds > _appLimit)
        {
            return TutorQuota.AppLimitReached;
        }

        var counted = await context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO lingohop.tutor_usage (user_id, day, seconds, input_tokens, output_tokens)
             VALUES ({userId}, {day}, {seconds}, 0, 0)
             ON CONFLICT (user_id, day) DO UPDATE SET seconds = tutor_usage.seconds + {seconds}
             WHERE tutor_usage.seconds + {seconds} <= {_learnerLimit}
             """,
            cancellationToken);

        return counted == 1 ? TutorQuota.Granted : TutorQuota.LearnerLimitReached;
    }

    /// <summary>
    /// Inserts when needed: a conversation that runs past midnight is billed on a day that has no
    /// time counted yet.
    /// </summary>
    public async Task RecordTokensAsync(
        Guid userId,
        DateOnly day,
        TutorTokens tokens,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        await ContextOf(scope).Database.ExecuteSqlAsync(
            $"""
             INSERT INTO lingohop.tutor_usage (user_id, day, seconds, input_tokens, output_tokens)
             VALUES ({userId}, {day}, 0, {tokens.Input}, {tokens.Output})
             ON CONFLICT (user_id, day) DO UPDATE
             SET input_tokens = tutor_usage.input_tokens + {tokens.Input},
                 output_tokens = tutor_usage.output_tokens + {tokens.Output}
             """,
            cancellationToken);
    }

    public async Task<TimeSpan> GetRemainingAsync(
        Guid userId,
        DateOnly day,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var used = await GetUsedAsync(ContextOf(scope), userId, day, cancellationToken);
        return TimeSpan.FromSeconds(Math.Max(0, _learnerLimit - used));
    }

    private static Task<int> GetUsedAsync(
        LingoHopDbContext context,
        Guid userId,
        DateOnly day,
        CancellationToken cancellationToken) =>
        Days(context)
            .Where(usage => usage.UserId == userId && usage.Day == day)
            .Select(usage => usage.Seconds)
            .FirstOrDefaultAsync(cancellationToken);

    private static IQueryable<TutorUsageDay> Days(LingoHopDbContext context) =>
        context.Set<TutorUsageDay>().AsNoTracking();

    private static LingoHopDbContext ContextOf(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<LingoHopDbContext>();
}

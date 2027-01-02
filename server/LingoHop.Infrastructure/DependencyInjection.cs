using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Events;
using LingoHop.Application.Abstractions.Security;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Abstractions.Transcription;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Decks;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Study;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using LingoHop.Infrastructure.Events;
using LingoHop.Infrastructure.Persistence;
using LingoHop.Infrastructure.Persistence.Repositories;
using LingoHop.Infrastructure.Randomisation;
using LingoHop.Infrastructure.Speech;
using LingoHop.Infrastructure.Speech.Deepgram;
using LingoHop.Infrastructure.Speech.Kokoro;
using LingoHop.Infrastructure.Telegram;
using LingoHop.Infrastructure.Time;
using LingoHop.Infrastructure.Transcription;
using LingoHop.Infrastructure.Tutoring;
using LingoHop.Infrastructure.Tutoring.Claude;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure;

/// <summary>Wires the adapters behind the Application layer's ports.</summary>
public static class DependencyInjection
{
    /// <summary>Name of the connection string read from configuration.</summary>
    public const string ConnectionStringName = "LingoHopDatabase";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = PostgresConnectionString.Resolve(configuration)
                               ?? throw new InvalidOperationException(
                                   $"Connection string '{ConnectionStringName}' is not configured. " +
                                   "Set ConnectionStrings__LingoHopDatabase or DATABASE_URL in the environment.");

        services.AddDbContext<LingoHopDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql
                .MigrationsHistoryTable("__ef_migrations_history", LingoHopDbContext.Schema)
                .EnableRetryOnFailure(maxRetryCount: 3)));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IDeckRepository, DeckRepository>();
        services.AddScoped<IStudySessionRepository, StudySessionRepository>();
        services.AddScoped<IFriendshipRepository, FriendshipRepository>();
        services.AddScoped<IConversationSessionRepository, ConversationSessionRepository>();
        services.AddScoped<ITutorSessionRepository, TutorSessionRepository>();

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ICardShuffler, RandomCardShuffler>();

        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection(TelegramOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<ITelegramInitDataValidator, TelegramInitDataValidator>();
        services.AddSingleton<IMiniAppLinks, TelegramMiniAppLinks>();

        // Not validated for an API key on start: without one the app still runs and
        // conversation uploads answer "transcription unavailable".
        services.AddOptions<DeepgramOptions>()
            .Bind(configuration.GetSection(DeepgramOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<ITranscriptionService, DeepgramTranscriptionService>((provider, http) =>
        {
            var deepgram = provider.GetRequiredService<IOptions<DeepgramOptions>>().Value;
            http.BaseAddress = new Uri(deepgram.BaseUrl);
            http.Timeout = deepgram.Timeout;
        });

        // Each stream opens its own WebSocket; the service itself holds no connection.
        services.AddSingleton<ILiveTranscriptionService, DeepgramLiveTranscriptionService>();

        services.AddOptions<TutorOptions>()
            .Bind(configuration.GetSection(TutorOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<ITutorUsage, TutorUsage>();
        services.AddSingleton<ITutorAccess, TutorAccess>();

        services.AddOptions<KokoroOptions>()
            .Bind(configuration.GetSection(KokoroOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<DeepgramListeningOptions>()
            .Bind(configuration.GetSection(DeepgramListeningOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<DeepgramVoiceOptions>()
            .Bind(configuration.GetSection(DeepgramVoiceOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The voice limits its own waiting, piece by piece.
        services.AddHttpClient(nameof(DeepgramSpeechSynthesizer))
            .ConfigureHttpClient(http => http.Timeout = Timeout.InfiniteTimeSpan);

        services.AddOptions<ClaudeOptions>()
            .Bind(configuration.GetSection(ClaudeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(CreateModel);
        services.AddSingleton(CreateRecognizer);
        services.AddSingleton(CreateVoice);

        return services;
    }

    /// <summary>
    /// Claude only where it was switched on, because it costs money; then it never falls back to
    /// the fake one, so a missing key shows.
    /// </summary>
    private static ITutorModel CreateModel(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<ClaudeOptions>>().Value.Enabled
            ? ActivatorUtilities.CreateInstance<ClaudeTutorModel>(provider)
            : ActivatorUtilities.CreateInstance<FakeTutorModel>(provider);

    /// <summary>
    /// Deepgram only where it was switched on, because it costs money; then it never falls back to
    /// the fake one, so a missing key shows.
    /// </summary>
    private static ISpeechRecognizer CreateRecognizer(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<DeepgramListeningOptions>>().Value.Enabled
            ? ActivatorUtilities.CreateInstance<DeepgramSpeechRecognizer>(provider)
            : ActivatorUtilities.CreateInstance<FakeSpeechRecognizer>(provider);

    /// <summary>
    /// Deepgram where it was switched on, without falling back, so a missing key shows. Otherwise
    /// Kokoro where its files are, or else the fake voice, which only works with UseFake.
    /// </summary>
    private static ISpeechSynthesizer CreateVoice(IServiceProvider provider)
    {
        if (provider.GetRequiredService<IOptions<DeepgramVoiceOptions>>().Value.Enabled)
        {
            return ActivatorUtilities.CreateInstance<DeepgramSpeechSynthesizer>(provider);
        }

        var files = new KokoroModelFiles(provider.GetRequiredService<IOptions<KokoroOptions>>().Value.ModelPath);
        var missing = files.Missing();
        if (missing.Count == 0)
        {
            return ActivatorUtilities.CreateInstance<KokoroSpeechSynthesizer>(provider);
        }

        provider.GetRequiredService<ILogger<KokoroSpeechSynthesizer>>().LogWarning(
            "The tutor has no real voice. Missing: {Missing}. See README, \"Tutor\".", string.Join(", ", missing));
        return ActivatorUtilities.CreateInstance<FakeSpeechSynthesizer>(provider);
    }
}

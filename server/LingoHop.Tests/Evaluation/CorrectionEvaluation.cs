using System.Diagnostics;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using LingoHop.Infrastructure.Tutoring.Claude;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LingoHop.Tests.Evaluation;

/// <summary>
/// Asks the real Claude to correct every example. <b>Costs money</b>, about a cent, so it never
/// runs with the other tests. See README, "Tests", for how to start it.
/// </summary>
public sealed class CorrectionEvaluation(ITestOutputHelper output)
{
    /// <summary>The API project's user-secrets, where the key is.</summary>
    private const string SecretsId = "lingohop-api-6f1c2a4e";

    /// <summary>Models vary, so a few misses are no reason to fail.</summary>
    private const double Required = 0.9;

    [Fact(Explicit = true)]
    public async Task Claude_finds_the_mistakes_and_leaves_good_english_alone()
    {
        var options = new ConfigurationBuilder()
            .AddUserSecrets(SecretsId)
            .AddEnvironmentVariables()
            .Build()
            .GetSection(ClaudeOptions.SectionName)
            .Get<ClaudeOptions>() ?? new ClaudeOptions();
        options.Enabled = true;
        Assert.True(options.HasApiKey, "Tutor:Claude:ApiKey is empty.");

        using var claude = new ClaudeTutorModel(Options.Create(options), NullLogger<ClaudeTutorModel>.Instance);
        var results = new (bool Passed, TutorModelCorrections Found, long Ms)[CorrectionExamples.All.Count];
        await Parallel.ForAsync(
            0,
            results.Length,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = 3,
                CancellationToken = TestContext.Current.CancellationToken,
            },
            async (index, cancellationToken) =>
            {
                var example = CorrectionExamples.All[index];
                var started = Stopwatch.GetTimestamp();
                var found = await claude.FindCorrectionsAsync(
                    new TutorModelRequest(
                        EnglishLevel.A2,
                        TutorTopic.FreeTalk,
                        [
                            new TutorModelTurn(TutorSpeaker.Tutor, example.Question, WasInterrupted: false),
                            new TutorModelTurn(TutorSpeaker.Learner, example.Said, WasInterrupted: false),
                        ]),
                    cancellationToken);
                results[index] = (
                    example.IsPassedBy(found.Items) && found.Items.All(IsExplained), found, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            });

        foreach (var (example, result) in CorrectionExamples.All.Zip(results))
        {
            output.WriteLine($"{(result.Passed ? "ok  " : "MISS")} {example.Said}  ({result.Ms} ms)");
            foreach (var correction in result.Found.Items)
            {
                output.WriteLine($"       {correction.Original} -> {correction.Corrected}");
                output.WriteLine($"       {correction.Explanation} / {correction.ExplanationRussian}");
            }
        }

        var passed = results.Count(result => result.Passed);
        var tokens = results.Aggregate(default(TutorTokens), (sum, result) => sum + result.Found.Tokens);
        output.WriteLine($"{passed} of {results.Length}; tokens in {tokens.Input}, out {tokens.Output}");
        Assert.True(passed >= Required * results.Length, $"Only {passed} of {results.Length} were right.");

        // Nobody notices a few of these in the number above, and learners cannot use them.
        var unexplained = results.Sum(result => result.Found.Items.Count(correction => !IsExplained(correction)));
        Assert.True(unexplained == 0, $"{unexplained} explanations were broken or cut off.");
    }

    /// <summary>In both languages and to the end. The tutor leaves out a Russian text that is not.</summary>
    private static bool IsExplained(TutorModelCorrection correction) =>
        correction.ExplanationRussian is not null
        && correction.Explanation.TrimEnd().TrimEnd('\'', '"', ')', '»', '’') is [.., '.' or '!' or '?'];
}

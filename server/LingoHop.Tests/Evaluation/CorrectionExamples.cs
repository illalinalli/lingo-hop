using LingoHop.Application.Abstractions.Tutoring;

namespace LingoHop.Tests.Evaluation;

/// <summary>
/// What learners say, and what the tutor should make of it. Half of the work is staying silent:
/// correcting good English is worse than missing a mistake.
/// </summary>
/// <param name="Said">The learner's turn, as speech recognition writes it.</param>
/// <param name="Wrong">Part of the mistake that has to be found; <c>null</c> when nothing is wrong.</param>
/// <param name="Right">What the correction has to contain: any one of these.</param>
public sealed record CorrectionExample(string Said, string? Wrong = null, params string[] Right)
{
    /// <summary>What the tutor asked before.</summary>
    public string Question { get; init; } = "Can you tell me more?";

    public bool IsPassedBy(IReadOnlyList<TutorModelCorrection> found) =>
        Wrong is null
            ? found.Count == 0
            : found.Any(correction =>
                correction.Original.Contains(Wrong, StringComparison.OrdinalIgnoreCase)
                && Right.Any(right => correction.Corrected.Contains(right, StringComparison.OrdinalIgnoreCase)));
}

public static class CorrectionExamples
{
    public static IReadOnlyList<CorrectionExample> All { get; } =
    [
        // Wrong word forms.
        new("Yesterday I goed to a cafe with my friend.", "goed", "went"),
        new("My brother buyed a new car.", "buyed", "bought"),
        new("She drinked tea and we talked a lot.", "drinked", "drank"),
        new("I have two childs and a dog.", "childs", "children"),
        new("This film is more better than the first one.", "more better", "better"),

        // Verbs.
        new("She don't like coffee.", "don't", "doesn't"),
        new("My sister work in a bank.", "work", "works"),
        new("Yesterday I go to the cinema with my friends.", "go", "went"),
        new("I am agree with you.", "am agree", "agree"),
        new("I am living here since five years.", "since", "for"),
        new("I want to go walk with my husband after the holidays.", "go walk", "go for a walk", "go walking", "take a walk", "walk with"),
        new("I enjoy to cook on weekends.", "to cook", "cooking"),
        new("He can to swim very well.", "can to", "can swim", "can"),
        new("If it will rain, we will stay at home.", "will rain", "rains"),

        // Questions, small words and word order.
        new("Where you live?", "you live", "do you live") { Question = "Do you want to ask me something?" },
        new("I listen music every day.", "listen", "listen to"),
        new("I depend from my parents.", "from", "on"),
        new("I like very much pizza.", "very much", "pizza very much", "really like"),
        new("I have many homework today.", "many", "a lot of", "much", "lots of"),
        new("I like coffee with much sugar.", "much", "a lot of", "lots of"),
        new("I am boring because there is nothing to do.", "boring", "bored"),

        // Nothing to correct.
        new("I went to the cinema yesterday and I liked the film."),
        new("Um, I usually, uh, I usually get up at seven."),
        new("yes i do i really like it") { Question = "Do you like music?" },
        new("Pizza and ice cream.") { Question = "What do you like to eat?" },
        new("No, I haven't.") { Question = "Have you ever been to London?" },
        new("Can I say much sugar?") { Question = "Do you like sweet coffee?" },
        new("I goed, sorry, I went to school by bus."),
        new("I'm gonna visit my grandma on Sunday."),
        new("My favourite colour is blue, and I live in a flat."),
        new("I've been learning English for two years."),
        new("Could you say that again, please?"),
        new("It was a good idea to create you.") { Question = "How do you like talking to me?" },
    ];
}

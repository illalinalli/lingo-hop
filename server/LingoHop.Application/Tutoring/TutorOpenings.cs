using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring;

/// <summary>
/// What the tutor says first. Fixed texts, so a conversation begins without waiting for the model.
/// Simple enough for every level.
/// </summary>
internal static class TutorOpenings
{
    public static string For(TutorTopic topic) => topic switch
    {
        TutorTopic.DailyLife => "Hi! Let's talk about your day. What did you do this morning?",
        TutorTopic.Travel => "Hi! Let's talk about travel. Which place do you want to visit?",
        TutorTopic.Food => "Hi! Let's talk about food. What do you like to eat?",
        TutorTopic.Work => "Hi! Let's talk about work and study. What do you do?",
        _ => "Hi! I'm your English tutor. What do you want to talk about today?",
    };
}

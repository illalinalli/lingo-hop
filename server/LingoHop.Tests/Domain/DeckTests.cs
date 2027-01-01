using LingoHop.Domain.Common;
using LingoHop.Domain.Decks;

namespace LingoHop.Tests.Domain;

public sealed class DeckTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Deck _deck = Deck.Create(Guid.NewGuid(), DeckTitle.Create("Travel"), DeckIcon.Default(), Now);

    [Fact]
    public void A_word_is_unique_in_a_deck_whatever_its_case()
    {
        Add("Ticket");

        Assert.Throws<DomainException>(() => Add(" ticket "));
    }

    [Fact]
    public void A_card_is_learned_after_three_correct_answers_in_a_row()
    {
        var card = Add("ticket");

        Review(card, true, true);
        Assert.False(card.Mastery.IsLearned);

        Review(card, true);
        Assert.True(card.Mastery.IsLearned);
    }

    [Fact]
    public void A_wrong_answer_starts_the_row_again_but_keeps_the_history()
    {
        var card = Add("ticket");

        Review(card, true, true, true, false);

        Assert.False(card.Mastery.IsLearned);
        Assert.Equal(0, card.Mastery.CorrectStreak);
        Assert.Equal(4, card.Mastery.TimesSeen);
        Assert.Equal(0.75, card.Mastery.Accuracy);
    }

    [Fact]
    public void Lessons_take_new_cards_first_then_weak_ones_then_learned_ones()
    {
        var learned = Add("learned");
        var strong = Add("strong");
        var weak = Add("weak");
        var fresh = Add("fresh");
        Review(learned, true, true, true);
        Review(strong, true);
        Review(weak, false);

        var queue = _deck.SelectCardsForStudy(10, cards => cards);

        Assert.Equal([fresh, weak, strong, learned], queue);
        Assert.Equal([fresh, weak], _deck.SelectCardsForStudy(2, cards => cards));
    }

    [Fact]
    public void Resetting_progress_makes_every_card_new_again()
    {
        var card = Add("ticket");
        Review(card, true, true, true);

        _deck.ResetProgress();

        Assert.True(card.Mastery.IsNew);
        Assert.Equal(0, _deck.LearnedCardCount);
    }

    private Card Add(string term) =>
        _deck.AddCard(Term.Create(term), Translation.Create("translation"), PartOfSpeech.Noun, null, Now);

    private void Review(Card card, params bool[] answers)
    {
        foreach (var known in answers)
        {
            _deck.RegisterReview(card.Id, known, Now);
        }
    }
}

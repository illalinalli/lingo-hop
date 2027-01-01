using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Tutoring.Talking;
using LingoHop.Infrastructure.Speech;

namespace LingoHop.Tests.Application;

public sealed class TutorTalkPartsTests
{
    [Fact]
    public void Sentences_come_out_as_soon_as_they_are_complete()
    {
        var splitter = new SentenceSplitter();

        Assert.Empty(splitter.Add("Hel"));
        Assert.Empty(splitter.Add("lo!"));
        Assert.Equal(["Hello!"], splitter.Add(" It costs 3.5"));
        Assert.Equal(["It costs 3.5 euros..."], splitter.Add(" euros... Really"));
        Assert.Equal("Really", splitter.Flush());
        Assert.Null(splitter.Flush());
    }

    [Fact]
    public void A_sentence_can_end_with_a_quotation_mark()
    {
        var splitter = new SentenceSplitter();

        Assert.Equal(
            ["Good question!", "We use \"say\" like this: \"She said hello.\""],
            splitter.Add("Good question! We use \"say\" like this: \"She said hello.\" We use \"tell\""));
        Assert.Equal("We use \"tell\"", splitter.Flush());
        Assert.Empty(splitter.Add("Say \"Hello!\" to your friend"));
    }

    [Fact]
    public void A_long_sentence_is_spoken_in_parts_and_a_short_one_whole()
    {
        var splitter = new SentenceSplitter();

        Assert.Equal(["Yes, I like tea, too."], splitter.Add("Yes, I like tea, too. "));
        Assert.Equal(
            ["We use this word when we talk about the past,"],
            splitter.Add("We use this word when we talk about the past, and the other one"));
    }

    [Fact]
    public async Task Waiting_is_measured_until_the_phone_plays_and_in_the_gaps()
    {
        var timing = new ReplyTiming(endOfTurnMs: 700);
        timing.HasText();
        timing.HasSound();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        timing.HasPlayed(100);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        timing.HasPlayed(150);
        var gaps = timing.GapsMs;
        timing.HasPlayed(150);

        Assert.True(timing.FirstTextMs <= timing.FirstSoundMs && timing.FirstSoundMs < timing.PlayingMs);
        Assert.InRange(timing.PlayingMs!.Value, 150, 1000);
        Assert.InRange(gaps!.Value, 200, 1500);
        Assert.Equal(gaps, timing.GapsMs);
        Assert.Null(new ReplyTiming(null).GapsMs);
    }

    [Fact]
    public void Endless_text_is_cut_at_a_space()
    {
        var sentences = new SentenceSplitter().Add(string.Concat(Enumerable.Repeat("word ", 100)));

        Assert.Equal(2, sentences.Count);
        Assert.All(sentences, sentence => Assert.EndsWith("word", sentence));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(300, "")] // In the middle of "Hello".
    [InlineData(1000, "Hello there.")]
    [InlineData(1990, "Hello there. How")] // "are" is not quite over.
    [InlineData(2700, "Hello there. How are")]
    [InlineData(5000, "Hello there. How are you now?")]
    public void Only_finished_words_were_heard(double playedMs, string heard)
    {
        var reply = new SpokenReply(1);
        Speak(reply, "Hello there.", 1000);
        Speak(reply, "How are you now?", 3200);
        reply.PlayedMs = playedMs;

        Assert.Equal(heard, reply.HeardText());
    }

    [Fact]
    public void A_sentence_whose_audio_is_still_coming_was_not_heard_to_its_end()
    {
        var reply = new SpokenReply(1);
        reply.BeginSentence("How are you now?");
        reply.AddAudio(Bytes(300));
        reply.PlayedMs = 300;

        Assert.Equal("How", reply.HeardText());
        Assert.False(reply.IsHeardCompletely);
    }

    [Fact]
    public async Task The_fake_recognizer_hears_speech_and_ignores_silence_and_clicks()
    {
        var ears = new FakeSpeechRecognition();
        await HearAsync(ears, loud: false, 500);
        await HearAsync(ears, loud: true, 100);
        await HearAsync(ears, loud: false, 500);
        await HearAsync(ears, loud: true, 1500);
        await HearAsync(ears, loud: false, 600); // Stops to think.
        await HearAsync(ears, loud: true, 500);
        await HearAsync(ears, loud: false, 1100);
        await ears.CompleteAsync();

        var events = await ears.ReadEventsAsync(TestContext.Current.CancellationToken)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.IsType<SpeechStarted>(events[0]);
        Assert.Equal("I goed to a cafe with my friend yesterday.", Assert.Single(events.OfType<SpeechFinished>()).Text);
        Assert.Contains(events, heard => heard is SpeechInProgress { Text: "I goed" });
    }

    private static void Speak(SpokenReply reply, string sentence, double ms)
    {
        reply.BeginSentence(sentence);
        reply.AddAudio(Bytes(ms));
        reply.EndSentence();
    }

    private static int Bytes(double ms) => (int)(ms * SpeechOutputFormat.SampleRate / 1000 * sizeof(short));

    private static async Task HearAsync(FakeSpeechRecognition ears, bool loud, int ms)
    {
        for (var sent = 0; sent < ms; sent += 100)
        {
            var chunk = new byte[3200];
            for (var i = 0; i < chunk.Length; i += 2)
            {
                BitConverter.TryWriteBytes(chunk.AsSpan(i), (short)(loud ? (i % 4 == 0 ? 4000 : -4000) : i % 20));
            }

            await ears.SendAudioAsync(chunk);
        }
    }
}

using LingoHop.Application.Abstractions.Speech;

namespace LingoHop.Infrastructure.Speech.Deepgram;

/// <summary>Turns Deepgram's <c>TurnInfo</c> events into what the tutor needs to know.</summary>
internal sealed class DeepgramTurns
{
    private bool _isSpeaking;
    private string _heard = "";

    public IEnumerable<SpeechHeard> On(string? turnEvent, string? transcript)
    {
        var text = transcript?.Trim() ?? "";

        switch (turnEvent)
        {
            // Updates keep coming during silence, without words.
            case "StartOfTurn" or "Update" when text.Length > 0:
                if (!_isSpeaking)
                {
                    _isSpeaking = true;
                    yield return new SpeechStarted();
                }

                if (text != _heard)
                {
                    _heard = text;
                    yield return new SpeechInProgress(text);
                }

                break;

            case "EndOfTurn" when _isSpeaking || text.Length > 0:
                if (!_isSpeaking)
                {
                    yield return new SpeechStarted();
                }

                _isSpeaking = false;
                _heard = "";
                yield return new SpeechFinished(text);
                break;
        }
    }

    /// <summary>
    /// The connection is over. Deepgram does not end a turn that was still going on, so what it
    /// heard last is what the learner said.
    /// </summary>
    public IEnumerable<SpeechHeard> Finish()
    {
        if (_isSpeaking)
        {
            _isSpeaking = false;
            yield return new SpeechFinished(_heard);
        }
    }
}

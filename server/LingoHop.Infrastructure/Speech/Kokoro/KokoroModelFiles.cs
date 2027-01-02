namespace LingoHop.Infrastructure.Speech.Kokoro;

/// <summary>The files of the voice: four from the model, one with rules for numbers, one of ours.</summary>
internal sealed class KokoroModelFiles(string modelPath)
{
    private readonly string _folder = modelPath.Length == 0 ? "" : Path.GetFullPath(modelPath);

    public string Folder => _folder;

    public string Model => Path.Combine(_folder, "model.onnx");

    public string Voices => Path.Combine(_folder, "voices.bin");

    public string Tokens => Path.Combine(_folder, "tokens.txt");

    /// <summary>Every word the model can say, with its sounds.</summary>
    public string Words => Path.Combine(_folder, "lexicon-us-en.txt");

    /// <summary>Turns "$3.50" and "7:30 pm" into words.</summary>
    public string NumberRules => Path.Combine(_folder, "english_tn.fst");

    /// <summary>Sounds that unknown words are put together from; comes with the app.</summary>
    public static string WordPieces => Path.Combine(AppContext.BaseDirectory, "kokoro-word-pieces.txt");

    /// <summary>Checked up front, because the native library does not survive a missing file.</summary>
    public IReadOnlyList<string> Missing() =>
        _folder.Length == 0
            ? ["Tutor:Kokoro:ModelPath"]
            : [.. new[] { Model, Voices, Tokens, Words, NumberRules, WordPieces }.Where(file => !File.Exists(file))];
}

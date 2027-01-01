using System.ComponentModel.DataAnnotations;

namespace LingoHop.Infrastructure.Speech.Kokoro;

/// <summary>Bound from the <c>Tutor:Kokoro</c> configuration section.</summary>
public sealed class KokoroOptions
{
    public const string SectionName = "Tutor:Kokoro";

    /// <summary>
    /// Folder with the model files (see README). Empty, or without the files, the voice is not used.
    /// </summary>
    public string ModelPath { get; set; } = "";

    /// <summary>Which of the model's 54 voices speaks; 3 is "af_heart", its best American one.</summary>
    [Range(0, 53)]
    public int Voice { get; set; } = 3;

    /// <summary>1 is normal; learners follow a little slower speech more easily.</summary>
    [Range(0.5, 2)]
    public float Speed { get; set; } = 0.9f;

    /// <summary>Processor threads. More than the physical fast cores makes it slower.</summary>
    [Range(1, 64)]
    public int Threads { get; set; } = 4;
}

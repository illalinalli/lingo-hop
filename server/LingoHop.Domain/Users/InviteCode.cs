using System.Security.Cryptography;
using LingoHop.Domain.Common;

namespace LingoHop.Domain.Users;

/// <summary>
/// A learner's personal invite code, carried in invite links as <c>startapp=friend_&lt;code&gt;</c>.
/// Random rather than derived from the user id, so a link cannot be built for someone who did
/// not share it, and it can be replaced when a link leaks.
/// </summary>
public sealed record InviteCode
{
    /// <summary>Random bytes per code: 128 bits, so guessing one is out of reach.</summary>
    private const int RandomBytes = 16;

    /// <summary>Base64url length of <see cref="RandomBytes"/> without padding.</summary>
    public const int Length = 22;

    private InviteCode(string value) => Value = value;

    public string Value { get; }

    /// <summary>A fresh random code made only of URL-safe characters (<c>A-Z a-z 0-9 - _</c>).</summary>
    public static InviteCode Generate()
    {
        Span<byte> bytes = stackalloc byte[RandomBytes];
        RandomNumberGenerator.Fill(bytes);

        return new InviteCode(Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_'));
    }

    public static InviteCode Create(string value)
    {
        DomainException.Require(IsWellFormed(value), "Invite code is not valid.");
        return new InviteCode(value);
    }

    /// <summary>Whether <paramref name="value"/> looks like a code, checked before any lookup.</summary>
    public static bool IsWellFormed(string? value) =>
        value is { Length: Length } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public override string ToString() => Value;
}

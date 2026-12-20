namespace LingoHop.Application.Abstractions.Security;

/// <summary>
/// The verified identity carried by a Telegram Mini App launch payload.
/// <para>
/// <c>StartParam</c> is the <c>startapp</c> value of the link the mini app was opened from,
/// e.g. <c>friend_…</c>. It is part of the signed payload, so the client cannot alter it.
/// </para>
/// </summary>
public sealed record TelegramIdentity(
    long TelegramUserId,
    string FirstName,
    string? LastName = null,
    string? Username = null,
    string? LanguageCode = null,
    string? StartParam = null);

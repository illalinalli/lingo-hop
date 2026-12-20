using LingoHop.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Telegram;

/// <summary>
/// Appends <c>startapp</c> to the configured direct link, e.g.
/// <c>https://t.me/lingohop_bot/app?startapp=friend_…</c>.
/// See https://core.telegram.org/bots/webapps#direct-link-mini-apps.
/// </summary>
internal sealed class TelegramMiniAppLinks(IOptions<TelegramOptions> options) : IMiniAppLinks
{
    private readonly string _miniAppUrl = options.Value.MiniAppUrl.Trim();

    public string? StartAppLink(string startParam)
    {
        if (!_miniAppUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var separator = _miniAppUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        return $"{_miniAppUrl}{separator}startapp={Uri.EscapeDataString(startParam)}";
    }
}

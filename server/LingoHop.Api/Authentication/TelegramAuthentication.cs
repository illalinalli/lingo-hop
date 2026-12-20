namespace LingoHop.Api.Authentication;

/// <summary>Constants for the Telegram Mini App authentication scheme.</summary>
public static class TelegramAuthentication
{
    /// <summary>Authentication scheme name.</summary>
    public const string SchemeName = "TelegramInitData";

    /// <summary>
    /// Preferred transport: <c>Authorization: tma &lt;initData&gt;</c>, the convention Telegram
    /// documents for Mini App back ends.
    /// </summary>
    public const string AuthorizationPrefix = "tma ";

    /// <summary>SignalR hubs live under this path.</summary>
    public const string HubsPathPrefix = "/hubs";

    /// <summary>How the SignalR client sends its access token - the initData - in a header.</summary>
    public const string BearerPrefix = "Bearer ";

    /// <summary>How the SignalR client sends its access token on WebSockets, which take no headers.</summary>
    public const string HubAccessTokenQuery = "access_token";

    /// <summary>Alternative header for clients that cannot set <c>Authorization</c>.</summary>
    public const string InitDataHeader = "X-Telegram-Init-Data";

    /// <summary>
    /// Development-only override that selects which fake learner a request belongs to,
    /// so several users can be simulated without a bot.
    /// </summary>
    public const string DevelopmentUserHeader = "X-Dev-Telegram-Id";

    /// <summary>
    /// Development-only stand-in for the signed <c>start_param</c>, so invite links can be
    /// exercised without a bot.
    /// </summary>
    public const string DevelopmentStartParamHeader = "X-Dev-Start-Param";

    /// <summary>Claim holding the numeric Telegram user id.</summary>
    public const string TelegramIdClaim = "telegram:id";

    public const string FirstNameClaim = "telegram:first_name";

    public const string LastNameClaim = "telegram:last_name";

    public const string UsernameClaim = "telegram:username";

    public const string LanguageCodeClaim = "telegram:language_code";

    /// <summary>The <c>startapp</c> value of the link the mini app was opened from.</summary>
    public const string StartParamClaim = "telegram:start_param";
}

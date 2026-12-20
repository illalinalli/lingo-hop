namespace LingoHop.Application.Abstractions;

/// <summary>
/// Builds <c>t.me</c> links that open the mini app. The bot and app names are deployment
/// settings, so the Application layer only asks for a link and never sees them.
/// </summary>
public interface IMiniAppLinks
{
    /// <summary>
    /// A link that opens the mini app with <paramref name="startParam"/> as its <c>startapp</c>
    /// value, or <c>null</c> when no mini app URL is configured.
    /// </summary>
    string? StartAppLink(string startParam);
}

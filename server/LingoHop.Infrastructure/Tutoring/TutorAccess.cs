using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Domain.Users;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Tutoring;

/// <summary>Nobody, unless the settings say otherwise: a forgotten setting must not cost money.</summary>
internal sealed class TutorAccess(IOptions<TutorOptions> options) : ITutorAccess
{
    public bool IsAllowed(User learner) =>
        options.Value.OpenToEveryone || options.Value.AllowedTelegramIds.Contains(learner.TelegramId.Value);
}

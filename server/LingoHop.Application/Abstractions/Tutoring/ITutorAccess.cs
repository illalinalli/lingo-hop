using LingoHop.Domain.Users;

namespace LingoHop.Application.Abstractions.Tutoring;

/// <summary>Who may talk to the tutor. It costs money, so it is opened to a few people first.</summary>
public interface ITutorAccess
{
    bool IsAllowed(User learner);
}

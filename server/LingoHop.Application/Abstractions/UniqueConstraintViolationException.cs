namespace LingoHop.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="IUnitOfWork.SaveChangesAsync"/> when the database refuses a write
/// because a unique constraint would be broken - typically two requests racing to create the
/// same thing. Use cases that can hit one catch it and return a conflict instead of a 500.
/// </summary>
public sealed class UniqueConstraintViolationException(string? constraintName, Exception innerException)
    : Exception($"Unique constraint '{constraintName ?? "unknown"}' was violated.", innerException)
{
    /// <summary>Name of the violated index or constraint, when the database reports it.</summary>
    public string? ConstraintName { get; } = constraintName;
}

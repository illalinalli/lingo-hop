namespace LingoHop.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="IUnitOfWork.SaveChangesAsync"/> when a row changed between being read
/// and being saved - another request got there first. Use cases that can hit one catch it and
/// return a conflict instead of a 500.
/// </summary>
public sealed class ConcurrencyConflictException(Exception innerException)
    : Exception("The data was changed by another request.", innerException);

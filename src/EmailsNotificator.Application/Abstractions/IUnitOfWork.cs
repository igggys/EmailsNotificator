namespace EmailsNotificator.Application.Abstractions;

public interface IUnitOfWork
{
    /// <exception cref="ConcurrencyConflictException">The data has already been changed by another service instance.</exception>
    /// <exception cref="UniqueConflictException">A uniqueness constraint was violated.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class ConcurrencyConflictException(Exception inner)
    : Exception("The data was changed concurrently.", inner);

public sealed class UniqueConflictException(Exception inner)
    : Exception("Such a record already exists.", inner);

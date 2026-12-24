using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EmailsNotificator.Infrastructure.Persistence;

public sealed class EmailsDbContext(DbContextOptions<EmailsDbContext> options) : DbContext(options), IUnitOfWork
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EmailsDbContext).Assembly);

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConcurrencyConflictException(exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            throw new UniqueConflictException(exception);
        }
    }
}

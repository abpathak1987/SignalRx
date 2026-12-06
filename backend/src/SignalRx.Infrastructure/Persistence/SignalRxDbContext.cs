using Microsoft.EntityFrameworkCore;

namespace SignalRx.Infrastructure.Persistence;

public class SignalRxDbContext(DbContextOptions<SignalRxDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SignalRxDbContext).Assembly);
    }
}

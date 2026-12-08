using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Lists;

namespace SignalRx.Infrastructure.Persistence;

public class SignalRxDbContext(DbContextOptions<SignalRxDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<ValueList> Lists => Set<ValueList>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SignalRxDbContext).Assembly);
    }
}

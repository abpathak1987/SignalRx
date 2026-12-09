using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Indeo;
using SignalRx.Domain.FieldSets;
using SignalRx.Domain.Lists;
using SignalRx.Domain.Patterns;

namespace SignalRx.Infrastructure.Persistence;

public class SignalRxDbContext(DbContextOptions<SignalRxDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<ValueList> Lists => Set<ValueList>();

    public DbSet<Pattern> Patterns => Set<Pattern>();

    public DbSet<FieldSet> FieldSets => Set<FieldSet>();

    public DbSet<IndeoRequest> IndeoRequests => Set<IndeoRequest>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SignalRxDbContext).Assembly);
    }
}

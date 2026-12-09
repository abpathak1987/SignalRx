using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SignalRx.Domain.Accounts;

namespace SignalRx.Infrastructure.Persistence.Configurations;

public class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.Property(workspace => workspace.Id).ValueGeneratedNever();
        builder.Property(workspace => workspace.Name).HasMaxLength(150);
        builder.Property(workspace => workspace.Slug).HasMaxLength(63);
        builder.HasIndex(workspace => workspace.Slug).IsUnique();
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.Property(user => user.Name).HasMaxLength(User.NameMaxLength);
        builder.Property(user => user.Email).HasMaxLength(User.EmailMaxLength);
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);
        builder.Property(user => user.PasswordHash).HasMaxLength(500);
        builder.HasIndex(user => user.Email).IsUnique().HasFilter("[PasswordHash] IS NOT NULL");

        // Compared exactly: identity providers issue subjects that differ only in case.
        builder.Property(user => user.SsoIssuer).HasMaxLength(255).UseCollation("Latin1_General_100_BIN2");
        builder.Property(user => user.SsoSubject).HasMaxLength(255).UseCollation("Latin1_General_100_BIN2");
        builder.HasIndex(user => new { user.WorkspaceId, user.SsoIssuer, user.SsoSubject }).IsUnique()
            .HasFilter("[SsoSubject] IS NOT NULL");
        builder.HasOne(user => user.Workspace).WithMany().HasForeignKey(user => user.WorkspaceId);
    }
}

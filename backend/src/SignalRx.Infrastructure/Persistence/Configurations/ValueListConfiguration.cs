using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Lists;

namespace SignalRx.Infrastructure.Persistence.Configurations;

public class ValueListConfiguration : IEntityTypeConfiguration<ValueList>
{
    public void Configure(EntityTypeBuilder<ValueList> builder)
    {
        builder.ToTable("Lists");
        builder.Property(list => list.Id).ValueGeneratedNever();
        builder.Property(list => list.Name).HasMaxLength(ValueList.NameMaxLength);
        builder.Property(list => list.Description).HasMaxLength(ValueList.DescriptionMaxLength);
        builder.Property(list => list.Type).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(list => new { list.WorkspaceId, list.Name }).IsUnique();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(list => list.WorkspaceId);
        builder.HasOne(list => list.CreatedBy).WithMany().HasForeignKey(list => list.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(list => list.UpdatedBy).WithMany().HasForeignKey(list => list.UpdatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Indeo;
using SignalRx.Domain.Lists;

namespace SignalRx.Infrastructure.Persistence.Configurations;

public class IndeoRequestConfiguration : IEntityTypeConfiguration<IndeoRequest>
{
    public void Configure(EntityTypeBuilder<IndeoRequest> builder)
    {
        builder.ToTable("IndeoRequests");
        builder.Property(request => request.Id).ValueGeneratedNever();
        builder.Property(request => request.DraftedName).HasMaxLength(ValueList.NameMaxLength);
        builder.Property(request => request.Model).HasMaxLength(100);
        builder.HasIndex(request => new { request.WorkspaceId, request.AskedAt });
        builder.HasOne<Workspace>().WithMany().HasForeignKey(request => request.WorkspaceId);
        builder.HasOne(request => request.User).WithMany().HasForeignKey(request => request.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

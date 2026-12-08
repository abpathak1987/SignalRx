using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Lists;

namespace SignalRx.Infrastructure.Persistence.Configurations;

public class ValueListConfiguration : IEntityTypeConfiguration<ValueList>
{
    // Keeps letters such as é as they are. Escaped, they take six times the space, and large texts are slow to read.
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public void Configure(EntityTypeBuilder<ValueList> builder)
    {
        builder.ToTable("Lists");
        builder.Property(list => list.Id).ValueGeneratedNever();
        builder.Property(list => list.Name).HasMaxLength(ValueList.NameMaxLength);
        builder.Property(list => list.Description).HasMaxLength(ValueList.DescriptionMaxLength);
        builder.Property(list => list.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(list => list.Type).HasConversion<string>().HasMaxLength(20);
        // One JSON document, because the rows are always read and replaced together.
        builder.Property(list => list.Rows).HasConversion(
            rows => JsonSerializer.Serialize(rows, Json),
            json => JsonSerializer.Deserialize<string[][]>(json, Json)!,
            new ValueComparer<string[][]>(
                (a, b) => ReferenceEquals(a, b), rows => rows.GetHashCode(), rows => rows));
        builder.Property(list => list.UpdatedAt).IsConcurrencyToken();
        builder.HasIndex(list => new { list.WorkspaceId, list.Kind, list.Name }).IsUnique();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(list => list.WorkspaceId);
        builder.HasOne(list => list.CreatedBy).WithMany().HasForeignKey(list => list.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(list => list.UpdatedBy).WithMany().HasForeignKey(list => list.UpdatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

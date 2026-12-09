using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.FieldSets;

namespace SignalRx.Infrastructure.Persistence.Configurations;

public class FieldSetConfiguration : IEntityTypeConfiguration<FieldSet>
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public void Configure(EntityTypeBuilder<FieldSet> builder)
    {
        builder.ToTable("FieldSets");
        builder.Property(set => set.Id).ValueGeneratedNever();
        builder.Property(set => set.Name).HasMaxLength(FieldSet.NameMaxLength);
        builder.Property(set => set.Description).HasMaxLength(FieldSet.DescriptionMaxLength);
        // One JSON document, because the fields are always read and replaced together.
        builder.Property(set => set.Fields).HasConversion(
            fields => JsonSerializer.Serialize(fields, Json),
            json => JsonSerializer.Deserialize<Field[]>(json, Json)!,
            new ValueComparer<Field[]>((a, b) => ReferenceEquals(a, b), fields => fields.GetHashCode(), fields => fields));
        builder.Property(set => set.UpdatedAt).IsConcurrencyToken();
        builder.HasIndex(set => new { set.WorkspaceId, set.Name }).IsUnique();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(set => set.WorkspaceId);
        builder.HasOne(set => set.CreatedBy).WithMany().HasForeignKey(set => set.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(set => set.UpdatedBy).WithMany().HasForeignKey(set => set.UpdatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

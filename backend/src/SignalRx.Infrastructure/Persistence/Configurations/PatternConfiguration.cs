using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Patterns;

namespace SignalRx.Infrastructure.Persistence.Configurations;

public class PatternConfiguration : IEntityTypeConfiguration<Pattern>
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public void Configure(EntityTypeBuilder<Pattern> builder)
    {
        builder.ToTable("Patterns");
        builder.Property(pattern => pattern.Id).ValueGeneratedNever();
        builder.Property(pattern => pattern.Name).HasMaxLength(Pattern.NameMaxLength);
        builder.Property(pattern => pattern.Description).HasMaxLength(Pattern.DescriptionMaxLength);
        builder.Property(pattern => pattern.Delimiter).HasMaxLength(5);
        // One JSON document, because the elements are always read and replaced together.
        builder.Property(pattern => pattern.Elements).HasConversion(
            elements => JsonSerializer.Serialize(elements, Json),
            json => JsonSerializer.Deserialize<PatternElement[]>(json, Json)!,
            new ValueComparer<PatternElement[]>(
                (a, b) => ReferenceEquals(a, b), elements => elements.GetHashCode(), elements => elements));
        builder.Property(pattern => pattern.UpdatedAt).IsConcurrencyToken();
        builder.HasIndex(pattern => new { pattern.WorkspaceId, pattern.Name }).IsUnique();
        builder.HasOne<Workspace>().WithMany().HasForeignKey(pattern => pattern.WorkspaceId);
        builder.HasOne(pattern => pattern.CreatedBy).WithMany().HasForeignKey(pattern => pattern.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(pattern => pattern.UpdatedBy).WithMany().HasForeignKey(pattern => pattern.UpdatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

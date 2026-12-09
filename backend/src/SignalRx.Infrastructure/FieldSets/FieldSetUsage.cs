using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.FieldSets;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.FieldSets;

/// <summary>Which lists and patterns the field sets of a workspace use.</summary>
/// <remarks>The fields are JSON, so this reads them all. A workspace has a few hundred field sets at most.</remarks>
public class FieldSetUsage
{
    private readonly ILookup<Guid, string> _byList;
    private readonly ILookup<Guid, string> _byPattern;

    private FieldSetUsage(List<(string Name, Field[] Fields)> sets)
    {
        _byList = sets
            .SelectMany(set => set.Fields.OfType<ListField>().Select(field => (field.ListId, set.Name)).Distinct())
            .ToLookup(use => use.ListId!.Value, use => use.Name);
        _byPattern = sets
            .SelectMany(set => set.Fields.OfType<AutofillField>().Select(field => (field.PatternId, set.Name)).Distinct())
            .ToLookup(use => use.PatternId!.Value, use => use.Name);
    }

    public static async Task<FieldSetUsage> ReadAsync(SignalRxDbContext db, Guid workspaceId, CancellationToken cancellationToken)
    {
        var sets = await db.FieldSets.Where(set => set.WorkspaceId == workspaceId)
            .OrderBy(set => set.Name).Select(set => new { set.Name, set.Fields }).ToListAsync(cancellationToken);
        return new([.. sets.Select(set => (set.Name, set.Fields))]);
    }

    /// <summary>The names of the field sets that use the list, in alphabetical order.</summary>
    public IReadOnlyList<string> OfList(Guid listId) => [.. _byList[listId]];

    public IReadOnlyList<string> OfPattern(Guid patternId) => [.. _byPattern[patternId]];
}

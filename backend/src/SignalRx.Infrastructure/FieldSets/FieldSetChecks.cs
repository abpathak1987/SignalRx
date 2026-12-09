using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.FieldSets;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.FieldSets;

public static class FieldSetChecks
{
    /// <summary>
    /// Tidies the fields and finds what is wrong with them, including lists and patterns that are not in the workspace.
    /// A field that uses a list with one column gets no column.
    /// </summary>
    public static async Task<FieldSetContent> CleanAsync(
        SignalRxDbContext db, Guid workspaceId, Field?[] fields, CancellationToken cancellationToken)
    {
        var content = FieldSetContent.Clean(fields);
        var errors = content.Errors.ToDictionary(error => error.Field, error => error.Message);

        var listIds = content.Fields.OfType<ListField>().Select(field => field.ListId).ToList();
        var lists = await db.Lists.Where(list => list.WorkspaceId == workspaceId && listIds.Contains(list.Id))
            .Select(list => new { list.Id, list.Columns }).ToDictionaryAsync(list => list.Id, list => list.Columns, cancellationToken);
        var patternIds = content.Fields.OfType<AutofillField>().Select(field => field.PatternId).ToList();
        var patterns = await db.Patterns.Where(pattern => pattern.WorkspaceId == workspaceId && patternIds.Contains(pattern.Id))
            .Select(pattern => pattern.Id).ToListAsync(cancellationToken);

        var clean = content.Fields;
        for (var index = 0; index < clean.Length; index++)
        {
            var key = $"fields[{index}]";
            if (errors.ContainsKey(key))
            {
                continue;
            }

            if (clean[index] is ListField { ListId: { } listId } listField)
            {
                if (!lists.TryGetValue(listId, out var columns))
                {
                    errors[key] = "The list does not exist any more. Choose another one.";
                }
                else if (columns.Count == 1)
                {
                    clean[index] = listField with { Column = null };
                }
                else if (!columns.Contains(listField.Column ?? ""))
                {
                    errors[key] = "Choose a column of the list.";
                }
            }

            if (clean[index] is AutofillField { PatternId: { } patternId } && !patterns.Contains(patternId))
            {
                errors[key] = "The pattern does not exist any more. Choose another one.";
            }
        }

        return new(clean, [.. errors.Select(error => (error.Key, error.Value))]);
    }
}

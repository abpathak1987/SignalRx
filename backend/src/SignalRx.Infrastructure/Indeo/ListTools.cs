using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Lists;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.Indeo;

/// <summary>Finds, reads and drafts lists and powered lists.</summary>
public class ListTools(SignalRxDbContext db, Guid workspaceId, IndeoList? openList) : IndeoTools
{
    private const int MaxFound = 50;

    /// <summary>Roughly how much of a list to send, because the model is paid by the amount of text.</summary>
    private const int MaxCharacters = 60_000;

    public static readonly IReadOnlyList<BetaToolUnion> Definitions =
    [
        Define("find_lists", "Find saved lists whose name or description contains a text. Returns id, section, name, type and description, not the values.", """
            {
              "query": { "type": "string", "description": "The text to look for, ignoring case. Empty for all lists." }
            }
            """),
        Define("read_list", "Read a saved list with its columns and values. Use find_lists first to get the id.", """
            {
              "list_id": { "type": "string" }
            }
            """),
        Define("draft_new_list", "Offer the user a new list. It opens on the list page, where the user checks and saves it. This ends your turn.", """
            {
              "section": { "type": "string", "enum": ["standard", "powered"], "description": "standard for Lists, powered for Powered lists. Use standard unless the user says powered." },
              "name": { "type": "string" },
              "description": { "type": ["string", "null"], "description": "Only if the user gives one or asks for one." },
              "type": { "type": "string", "enum": ["dropdown", "dependent", "drill_down"] },
              "columns": { "type": "array", "items": { "type": "string" }, "description": "Exactly 1 name for dropdown, 2 to 10 for the other types." },
              "rows": { "type": "array", "items": { "type": "array", "items": { "type": "string" } }, "description": "Each row has one value for every column." },
              "reply": { "type": "string", "description": "What to tell the user about the draft, in one or two sentences." }
            }
            """),
        Define("draft_list_changes", "Offer the user changes to an existing list. They open on the list page, where the user checks and saves them. Rows that you do not mention stay as they are. This ends your turn.", """
            {
              "list_id": { "type": ["string", "null"], "description": "The id of a saved list, or null for the list that the user has open." },
              "name": { "type": ["string", "null"], "description": "A new name, or null to keep it." },
              "description": { "type": ["string", "null"], "description": "A new description, or null to keep it." },
              "remove_rows": { "type": "array", "items": { "type": "integer" }, "description": "The numbers of the rows to remove, counted from 1 before any change." },
              "add_rows": { "type": "array", "items": { "type": "array", "items": { "type": "string" } }, "description": "Rows to add at the end. To correct a row, remove it and add it again." },
              "reply": { "type": "string", "description": "What to tell the user about the changes, in one or two sentences." }
            }
            """),
    ];

    protected override async Task<string?> TryRunAsync(BetaToolUseBlock call, CancellationToken cancellationToken) => call.Name switch
    {
        "find_lists" => await FindAsync(Read<FindInput>(call), cancellationToken),
        "read_list" => Describe(Get(Read<ReadInput>(call).ListId)),
        "draft_new_list" => await DraftNewAsync(Read<NewListInput>(call), cancellationToken),
        "draft_list_changes" => await DraftChangesAsync(Read<ChangesInput>(call), cancellationToken),
        _ => null,
    };

    /// <summary>The list as JSON, with as many rows as fit.</summary>
    public static string Describe(IndeoList list)
    {
        var characters = 0;
        var shown = list.Rows.TakeWhile(row => (characters += row.Sum(value => value.Length + 3)) <= MaxCharacters).ToArray();
        return JsonSerializer.Serialize(new
        {
            list.Id,
            Section = list.Kind,
            list.Name,
            list.Description,
            list.Type,
            list.Columns,
            RowCount = list.Rows.Length,
            Note = shown.Length < list.Rows.Length ? $"Too long to show: these are only the first {shown.Length} rows. Tell the user if that matters." : null,
            Rows = shown,
        }, Json);
    }

    private async Task<string> FindAsync(FindInput input, CancellationToken cancellationToken)
    {
        var query = input.Query.Trim();
        var lists = await SavedLists
            .Where(list => list.Name.Contains(query) || list.Description!.Contains(query))
            .OrderBy(list => list.Name)
            .Select(list => new { list.Id, Section = list.Kind, list.Name, list.Type, list.Description })
            .Take(MaxFound + 1).ToListAsync(cancellationToken);
        return JsonSerializer.Serialize(new { Lists = lists.Take(MaxFound), HasMore = lists.Count > MaxFound }, Json);
    }

    private async Task<string> DraftNewAsync(NewListInput input, CancellationToken cancellationToken)
    {
        var list = new IndeoList(null, input.Section, input.Name, input.Description, input.Type, input.Columns, input.Rows);
        return await OfferAsync(list, isNewList: true, input.Reply, cancellationToken);
    }

    private async Task<string> DraftChangesAsync(ChangesInput input, CancellationToken cancellationToken)
    {
        var list = input.ListId is null
            ? openList ?? throw new ToolException("The user has no list open. Give a list_id, or use draft_new_list.")
            : Get(input.ListId);
        if (input.RemoveRows.FirstOrDefault(number => number < 1 || number > list.Rows.Length) is var wrong and not 0)
        {
            throw new ToolException($"There is no row {wrong}. The list has {list.Rows.Length} rows.");
        }

        var removed = input.RemoveRows.ToHashSet();
        return await OfferAsync(
            list with
            {
                Name = input.Name ?? list.Name,
                Description = input.Description ?? list.Description,
                Rows = [.. list.Rows.Where((_, index) => !removed.Contains(index + 1)), .. input.AddRows],
            },
            isNewList: false, input.Reply, cancellationToken);
    }

    /// <summary>Checks a draft with the same rules as saving does, so that the user gets one they can save.</summary>
    private async Task<string> OfferAsync(IndeoList list, bool isNewList, string reply, CancellationToken cancellationToken)
    {
        var name = list.Name.Trim();
        var description = string.IsNullOrWhiteSpace(list.Description) ? null : list.Description.Trim();
        var values = ListValues.Clean(list.Type, [.. list.Columns], list.Rows);
        var errors = values.Errors.Select(error => error.Message).ToList();
        if (name.Length > ValueList.NameMaxLength || (isNewList && name == ""))
        {
            errors.Add($"The name must have 1 to {ValueList.NameMaxLength} characters.");
        }

        if (description?.Length > ValueList.DescriptionMaxLength)
        {
            errors.Add($"The description can have at most {ValueList.DescriptionMaxLength} characters.");
        }

        if (await SavedLists.AnyAsync(other => other.Kind == list.Kind && other.Name == name && other.Id != list.Id, cancellationToken))
        {
            errors.Add($"There already is a list called “{name}”. Ask the user whether to change that one or to use another name.");
        }

        if (errors.Count > 0)
        {
            throw new ToolException($"The draft was not offered. {string.Join(' ', errors)} Rows are counted after your changes.");
        }

        Answer = new IndeoAnswer(
            reply, isNewList, List: list with { Name = name, Description = description, Columns = values.Columns, Rows = values.Rows });
        return "The draft was offered.";
    }

    private IQueryable<ValueList> SavedLists => db.Lists.Where(list => list.WorkspaceId == workspaceId);

    private IndeoList Get(string listId)
    {
        if (!Guid.TryParse(listId, out var id))
        {
            throw new ToolException("This is not the id of a list. Use find_lists to get it.");
        }

        // What the user has open may have changes that are not saved yet.
        if (openList?.Id == id)
        {
            return openList;
        }

        // Not async on purpose: SqlClient takes seconds to read a value of several megabytes asynchronously.
        return SavedLists.Where(list => list.Id == id)
            .Select(list => new IndeoList(
                list.Id, list.Kind, list.Name, list.Description, list.Type, list.Columns, list.Rows, list.UpdatedAt))
            .SingleOrDefault() ?? throw new ToolException("There is no list with this id. Use find_lists to get it.");
    }

    private record FindInput(string Query);

    private record ReadInput(string ListId);

    private record NewListInput(
        ListKind Section, string Name, string? Description, ListType Type, string[] Columns, string[][] Rows, string Reply);

    private record ChangesInput(
        string? ListId, string? Name, string? Description, int[] RemoveRows, string[][] AddRows, string Reply);
}

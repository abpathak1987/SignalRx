using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.FieldSets;
using SignalRx.Domain.Patterns;
using SignalRx.Infrastructure.FieldSets;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.Indeo;

/// <summary>Finds, reads and drafts field sets.</summary>
public class FieldSetTools(SignalRxDbContext db, Guid workspaceId, IndeoFieldSet? openFieldSet) : IndeoTools
{
    private const int MaxFound = 50;

    private const string Common = """
        "name": { "type": "string", "description": "Unique within the field set. Other fields refer to it by this name." },
        "description": { "type": "string", "description": "Empty for none." },
        "is_required": { "type": "boolean", "description": "Whether a submission needs a value. False unless the user asks for it." }
        """;

    public static readonly IReadOnlyList<BetaToolUnion> Definitions =
    [
        Define("find_field_sets", "Find saved field sets whose name or description contains a text. Returns id, name, description and the number of fields.", """
            {
              "query": { "type": "string", "description": "The text to look for, ignoring case. Empty for all field sets." }
            }
            """),
        Define("read_field_set", "Read a saved field set with its fields. Use find_field_sets first to get the id.", """
            {
              "field_set_id": { "type": "string" }
            }
            """),
        Define("draft_field_set", "Offer the user a new field set, or a changed version of an existing one. It opens on the field set page, where the user checks and saves it. Give the whole field set as it should become, including the fields that stay the same. This ends your turn.", $$"""
            {
              "target": { "type": "string", "description": "\"new\" for a new field set, \"open\" to change the field set that the user has open, or the id of a saved field set that you have read." },
              "name": { "type": "string" },
              "description": { "type": ["string", "null"], "description": "For a new field set, only if the user gives one or asks for one." },
              "fields": {
                "type": "array",
                "description": "At most {{FieldSet.MaxFields}} fields, in the order of the dataset's columns.",
                "items": {
                  "anyOf": [
                    {{Field("text", "")}},
                    {{Field("number", "")}},
                    {{Field("date", $$""" "format": { "type": "string", "enum": {{JsonSerializer.Serialize(DateElement.Formats)}} } """)}},
                    {{Field("list", """ "list_id": { "type": "string", "description": "From find_lists." }, "column": { "type": "string", "description": "For a list with several columns, the one to choose from. Empty otherwise." } """)}},
                    {{Field("constant", """ "value": { "type": "string" } """)}},
                    {{Field("autoNumber", """ "start": { "type": "integer" }, "digits": { "type": "integer" } """)}},
                    {{Field("autofill", """ "pattern_id": { "type": "string", "description": "From find_patterns." } """)}},
                    {{Field("concatenation", $$""" "fields": { "type": "array", "items": { "type": "string" }, "description": "The names of at least two other fields of this field set." }, "delimiter": { "type": "string", "enum": {{JsonSerializer.Serialize(Pattern.Delimiters)}} } """)}}
                  ]
                }
              },
              "reply": { "type": "string", "description": "What to tell the user about the draft, in one or two sentences." }
            }
            """, strict: false),
    ];

    /// <summary>The field sets whose contents the model has seen, so that it does not replace one it does not know.</summary>
    private readonly Dictionary<Guid, IndeoFieldSet> _read = [];

    public static string Describe(IndeoFieldSet set) => JsonSerializer.Serialize(new { set.Id, set.Name, set.Description, set.Fields }, Json);

    protected override async Task<string?> TryRunAsync(BetaToolUseBlock call, CancellationToken cancellationToken) => call.Name switch
    {
        "find_field_sets" => await FindAsync(Read<FindInput>(call), cancellationToken),
        "read_field_set" => await ReadAsync(Read<ReadInput>(call), cancellationToken),
        "draft_field_set" => await DraftAsync(Read<DraftInput>(call), cancellationToken),
        _ => null,
    };

    private IQueryable<FieldSet> SavedFieldSets => db.FieldSets.Where(set => set.WorkspaceId == workspaceId);

    private async Task<string> FindAsync(FindInput input, CancellationToken cancellationToken)
    {
        var query = input.Query.Trim();
        var sets = await SavedFieldSets
            .Where(set => set.Name.Contains(query) || set.Description!.Contains(query))
            .OrderBy(set => set.Name)
            .Select(set => new { set.Id, set.Name, set.Description, set.Fields })
            .Take(MaxFound + 1).ToListAsync(cancellationToken);
        return JsonSerializer.Serialize(new
        {
            FieldSets = sets.Take(MaxFound).Select(set => new { set.Id, set.Name, set.Description, FieldCount = set.Fields.Length }),
            HasMore = sets.Count > MaxFound,
        }, Json);
    }

    private async Task<string> ReadAsync(ReadInput input, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(input.FieldSetId, out var id))
        {
            throw new ToolException("This is not the id of a field set. Use find_field_sets to get it.");
        }

        // What the user has open may have changes that are not saved yet.
        var set = openFieldSet?.Id == id
            ? openFieldSet
            : await SavedFieldSets.Where(s => s.Id == id)
                .Select(s => new IndeoFieldSet(s.Id, s.Name, s.Description, s.Fields, s.UpdatedAt))
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new ToolException("There is no field set with this id. Use find_field_sets to get it.");
        _read[id] = set;
        return Describe(set);
    }

    /// <summary>Checks a draft with the same rules as saving does, so that the user gets one they can save.</summary>
    private async Task<string> DraftAsync(DraftInput input, CancellationToken cancellationToken)
    {
        var current = FindTarget(input.Target ?? "");
        var name = input.Name?.Trim() ?? "";
        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        var content = await FieldSetChecks.CleanAsync(db, workspaceId, input.Fields ?? [], cancellationToken);
        var errors = content.Errors.Select(error => $"{error.Field}: {error.Message}").ToList();
        // A field set that the user has not named yet can stay so.
        if (name.Length > FieldSet.NameMaxLength || (name == "" && current?.Name != ""))
        {
            errors.Add($"The name must have 1 to {FieldSet.NameMaxLength} characters.");
        }

        if (description?.Length > FieldSet.DescriptionMaxLength)
        {
            errors.Add($"The description can have at most {FieldSet.DescriptionMaxLength} characters.");
        }

        var id = current?.Id;
        if (await SavedFieldSets.AnyAsync(other => other.Name == name && other.Id != id, cancellationToken))
        {
            errors.Add($"There already is a field set called “{name}”. Ask the user whether to change that one or to use another name.");
        }

        if (errors.Count > 0)
        {
            throw new ToolException($"The draft was not offered. {string.Join(' ', errors)} Fields are counted from 0.");
        }

        Answer = new IndeoAnswer(input.Reply ?? "Here is a draft.", IsNew: current is null, FieldSet: new IndeoFieldSet(
            id, name, description, content.Fields, current?.UpdatedAt));
        return "The draft was offered.";
    }

    /// <summary>The field set to change, or null for a new one.</summary>
    private IndeoFieldSet? FindTarget(string target)
    {
        if (target == "new")
        {
            return null;
        }

        if (target == "open" || (Guid.TryParse(target, out var id) && openFieldSet?.Id == id))
        {
            return openFieldSet ?? throw new ToolException("The user has no field set open. Give the id of a saved field set, or \"new\".");
        }

        return _read.GetValueOrDefault(id) ?? throw new ToolException("Read the field set with read_field_set first, then give its whole new version.");
    }

    private static string Field(string type, string properties) => $$"""
        {
          "type": "object",
          "properties": { "type": { "type": "string", "enum": ["{{type}}"] }, {{Common}}{{(properties == "" ? "" : ", " + properties)}} },
          "required": {{JsonSerializer.Serialize(new[] { "type", "name", "description", "is_required" }.Concat(
              JsonSerializer.Deserialize<Dictionary<string, JsonElement>>($"{{{properties}}}")!.Keys))}},
          "additionalProperties": false
        }
        """;

    private record FindInput(string Query);

    private record ReadInput(string FieldSetId);

    // Not strict, so fields may be missing.
    private record DraftInput(string? Target, string? Name, string? Description, Field?[]? Fields, string? Reply);
}

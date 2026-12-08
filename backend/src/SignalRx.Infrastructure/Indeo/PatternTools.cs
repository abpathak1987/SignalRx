using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Patterns;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure.Indeo;

/// <summary>Finds, reads and drafts patterns.</summary>
public class PatternTools(SignalRxDbContext db, Guid workspaceId, IndeoPattern? openPattern) : IndeoTools
{
    private const int MaxFound = 50;

    public static readonly IReadOnlyList<BetaToolUnion> Definitions =
    [
        Define("find_patterns", "Find saved patterns whose name or description contains a text. Returns id, name and description, not the elements.", """
            {
              "query": { "type": "string", "description": "The text to look for, ignoring case. Empty for all patterns." }
            }
            """),
        Define("read_pattern", "Read a saved pattern with its elements and settings. Use find_patterns first to get the id.", """
            {
              "pattern_id": { "type": "string" }
            }
            """),
        Define("draft_pattern", "Offer the user a new pattern, or a changed version of an existing one. It opens on the pattern page, where the user checks and saves it. Give the whole pattern as it should become, including what stays the same. This ends your turn.", $$"""
            {
              "target": { "type": "string", "description": "\"new\" for a new pattern, \"open\" to change the pattern that the user has open, or the id of a saved pattern that you have read." },
              "name": { "type": "string" },
              "description": { "type": ["string", "null"], "description": "For a new pattern, only if the user gives one or asks for one." },
              "elements": {
                "type": "array",
                "description": "1 to {{Pattern.MaxElements}} elements, in the order in which they form the code.",
                "items": {
                  "anyOf": [
                    {{Element("constant", """ "value": { "type": "string" } """, "value")}},
                    {{Element("variable", """ "name": { "type": "string" } """, "name")}},
                    {{Element("autoNumber", """ "start": { "type": "integer" }, "digits": { "type": "integer" } """, "start", "digits")}},
                    {{Element("date", $$""" "format": { "type": "string", "enum": {{JsonSerializer.Serialize(DateElement.Formats)}} } """, "format")}},
                    {{Element("random", """ "length": { "type": "integer" }, "characters": { "type": "string", "enum": ["letters_and_digits", "letters", "digits"] } """, "length", "characters")}}
                  ]
                }
              },
              "delimiter": { "type": "string", "enum": {{JsonSerializer.Serialize(Pattern.Delimiters)}}, "description": "What stands between all elements. Empty for nothing." },
              "is_unlocked": { "type": "boolean", "description": "Whether people may change the code in their submission. False unless the user asks for it." },
              "requires_uniqueness": { "type": "boolean", "description": "Whether a code may be used only once across all templates. False unless the user asks for it." },
              "reply": { "type": "string", "description": "What to tell the user about the draft, in one or two sentences." }
            }
            """),
    ];

    /// <summary>The patterns whose contents the model has seen, so that it does not replace one it does not know.</summary>
    private readonly Dictionary<Guid, IndeoPattern> _read = [];

    public static string Describe(IndeoPattern pattern) => JsonSerializer.Serialize(new
    {
        pattern.Id,
        pattern.Name,
        pattern.Description,
        pattern.Elements,
        pattern.Delimiter,
        pattern.IsUnlocked,
        pattern.RequiresUniqueness,
    }, Json);

    protected override async Task<string?> TryRunAsync(BetaToolUseBlock call, CancellationToken cancellationToken) => call.Name switch
    {
        "find_patterns" => await FindAsync(Read<FindInput>(call), cancellationToken),
        "read_pattern" => await ReadAsync(Read<ReadInput>(call), cancellationToken),
        "draft_pattern" => await DraftAsync(Read<DraftInput>(call), cancellationToken),
        _ => null,
    };

    private IQueryable<Pattern> SavedPatterns => db.Patterns.Where(pattern => pattern.WorkspaceId == workspaceId);

    private async Task<string> FindAsync(FindInput input, CancellationToken cancellationToken)
    {
        var query = input.Query.Trim();
        var patterns = await SavedPatterns
            .Where(pattern => pattern.Name.Contains(query) || pattern.Description!.Contains(query))
            .OrderBy(pattern => pattern.Name)
            .Select(pattern => new { pattern.Id, pattern.Name, pattern.Description })
            .Take(MaxFound + 1).ToListAsync(cancellationToken);
        return JsonSerializer.Serialize(new { Patterns = patterns.Take(MaxFound), HasMore = patterns.Count > MaxFound }, Json);
    }

    private async Task<string> ReadAsync(ReadInput input, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(input.PatternId, out var id))
        {
            throw new ToolException("This is not the id of a pattern. Use find_patterns to get it.");
        }

        // What the user has open may have changes that are not saved yet.
        var pattern = openPattern?.Id == id
            ? openPattern
            : await SavedPatterns.Where(p => p.Id == id)
                .Select(p => new IndeoPattern(
                    p.Id, p.Name, p.Description, p.Elements, p.Delimiter, p.IsUnlocked, p.RequiresUniqueness, p.UpdatedAt))
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new ToolException("There is no pattern with this id. Use find_patterns to get it.");
        _read[id] = pattern;
        return Describe(pattern);
    }

    /// <summary>Checks a draft with the same rules as saving does, so that the user gets one they can save.</summary>
    private async Task<string> DraftAsync(DraftInput input, CancellationToken cancellationToken)
    {
        var current = FindTarget(input.Target);
        var name = input.Name.Trim();
        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        var content = PatternContent.Clean(input.Elements, input.Delimiter);
        var errors = content.Errors.Select(error => $"{error.Field}: {error.Message}").ToList();
        // A pattern that the user has not named yet can stay so.
        if (name.Length > Pattern.NameMaxLength || (name == "" && current?.Name != ""))
        {
            errors.Add($"The name must have 1 to {Pattern.NameMaxLength} characters.");
        }

        if (description?.Length > Pattern.DescriptionMaxLength)
        {
            errors.Add($"The description can have at most {Pattern.DescriptionMaxLength} characters.");
        }

        var id = current?.Id;
        if (await SavedPatterns.AnyAsync(other => other.Name == name && other.Id != id, cancellationToken))
        {
            errors.Add($"There already is a pattern called “{name}”. Ask the user whether to change that one or to use another name.");
        }

        if (errors.Count > 0)
        {
            throw new ToolException($"The draft was not offered. {string.Join(' ', errors)} Elements are counted from 0.");
        }

        Answer = new IndeoAnswer(input.Reply, IsNew: current is null, Pattern: new IndeoPattern(
            id, name, description, content.Elements, content.Delimiter, input.IsUnlocked, input.RequiresUniqueness, current?.UpdatedAt));
        return "The draft was offered.";
    }

    /// <summary>The pattern to change, or null for a new one.</summary>
    private IndeoPattern? FindTarget(string target)
    {
        if (target == "new")
        {
            return null;
        }

        if (target == "open" || (Guid.TryParse(target, out var id) && openPattern?.Id == id))
        {
            return openPattern ?? throw new ToolException("The user has no pattern open. Give the id of a saved pattern, or \"new\".");
        }

        return _read.GetValueOrDefault(id) ?? throw new ToolException("Read the pattern with read_pattern first, then give its whole new version.");
    }

    private static string Element(string type, string properties, params string[] names) => $$"""
        {
          "type": "object",
          "properties": { "type": { "type": "string", "enum": ["{{type}}"] }, {{properties}} },
          "required": {{JsonSerializer.Serialize(names.Prepend("type"))}},
          "additionalProperties": false
        }
        """;

    private record FindInput(string Query);

    private record ReadInput(string PatternId);

    private record DraftInput(
        string Target, string Name, string? Description, PatternElement[] Elements, string Delimiter,
        bool IsUnlocked, bool RequiresUniqueness, string Reply);
}

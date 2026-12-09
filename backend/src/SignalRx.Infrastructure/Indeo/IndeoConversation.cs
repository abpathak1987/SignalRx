using SignalRx.Domain.FieldSets;
using SignalRx.Domain.Lists;
using SignalRx.Domain.Patterns;

namespace SignalRx.Infrastructure.Indeo;

/// <summary>An earlier question with its answer.</summary>
public record IndeoTurn(string Question, string Answer);

/// <summary>A list as the assistant works with it: one that the user has open, has saved, or is being offered.</summary>
/// <param name="Id">Null if the list was never saved.</param>
/// <param name="UpdatedAt">The saved version that a draft is based on. Null if it is based on what the user has open.</param>
public record IndeoList(
    Guid? Id, ListKind Kind, string Name, string? Description, ListType Type,
    IReadOnlyList<string> Columns, string[][] Rows, DateTime? UpdatedAt = null);

/// <summary>A pattern as the assistant works with it.</summary>
/// <param name="Id">Null if the pattern was never saved.</param>
/// <param name="UpdatedAt">The saved version that a draft is based on. Null if it is based on what the user has open.</param>
public record IndeoPattern(
    Guid? Id, string Name, string? Description, PatternElement[] Elements, string Delimiter,
    bool IsUnlocked, bool RequiresUniqueness, DateTime? UpdatedAt = null);

/// <summary>A field set as the assistant works with it.</summary>
/// <param name="Id">Null if the field set was never saved.</param>
/// <param name="UpdatedAt">The saved version that a draft is based on. Null if it is based on what the user has open.</param>
public record IndeoFieldSet(Guid? Id, string Name, string? Description, Field[] Fields, DateTime? UpdatedAt = null);

/// <summary>An answer, with at most one draft. Nothing is saved: the page shows the draft, and the user decides.</summary>
/// <param name="IsNew">Whether the draft is something new, rather than a change to what it was based on.</param>
public record IndeoAnswer(string Text, bool IsNew = false, IndeoList? List = null, IndeoPattern? Pattern = null, IndeoFieldSet? FieldSet = null);

/// <summary>The assistant could not answer. The message is for the user.</summary>
public class IndeoException(string message, bool isLimit = false, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Whether the client has used up its questions for now.</summary>
    public bool IsLimit { get; } = isLimit;
}

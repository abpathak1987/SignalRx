using System.Text.Json.Serialization;
using SignalRx.Domain.Patterns;

namespace SignalRx.Domain.FieldSets;

/// <summary>One column of a dataset. In JSON, <c>type</c> says which kind it is.</summary>
// Not abstract, so that JSON without a type gives a field with an error instead of an exception.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TextField), "text")]
[JsonDerivedType(typeof(NumberField), "number")]
[JsonDerivedType(typeof(DateField), "date")]
[JsonDerivedType(typeof(ListField), "list")]
[JsonDerivedType(typeof(ConstantField), "constant")]
[JsonDerivedType(typeof(AutoNumberField), "autoNumber")]
[JsonDerivedType(typeof(AutofillField), "autofill")]
[JsonDerivedType(typeof(ConcatenationField), "concatenation")]
public record Field
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const int ValueMaxLength = 200;

    /// <summary>Unique within the field set, ignoring case. Other fields refer to it by name.</summary>
    public string? Name { get; init; }

    public string? Description { get; init; }

    /// <summary>Whether a submission needs a value for it.</summary>
    public bool IsRequired { get; init; }

    /// <summary>Without spaces around its text.</summary>
    public virtual Field Clean() => this with
    {
        Name = Name?.Trim(),
        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
    };

    /// <summary>What is wrong with the settings of a clean field, or null.</summary>
    public virtual string? FindError() => "Choose the type of field.";
}

/// <summary>Any text that people type.</summary>
public record TextField : Field
{
    public override string? FindError() => null;
}

/// <summary>A number that people type.</summary>
public record NumberField : Field
{
    public override string? FindError() => null;
}

/// <summary>A date that people choose, shown in one format.</summary>
public record DateField(string? Format) : Field
{
    public override string? FindError() => DateElement.Formats.Contains(Format) ? null : "Choose a date format.";
}

/// <summary>A value from a list. For a list with several columns, from one of them.</summary>
public record ListField(Guid? ListId, string? Column) : Field
{
    public override Field Clean() => (ListField)base.Clean() with
    {
        Column = string.IsNullOrWhiteSpace(Column) ? null : Column.Trim(),
    };

    public override string? FindError() => ListId is null ? "Choose a list." : null;
}

/// <summary>The same value in every row.</summary>
public record ConstantField(string? Value) : Field
{
    public override Field Clean() => (ConstantField)base.Clean() with { Value = Value?.Trim() };

    public override string? FindError() =>
        string.IsNullOrEmpty(Value) ? "Enter the value."
        : Value.Length > ValueMaxLength ? $"Use {ValueMaxLength} characters or fewer for the value."
        : null;
}

/// <summary>A number that goes up by one with every row, with zeros in front up to the number of digits.</summary>
public record AutoNumberField(int? Start, int? Digits) : Field
{
    public override string? FindError() => new AutoNumberElement(Start, Digits).FindError();
}

/// <summary>A code that a pattern makes for every row.</summary>
public record AutofillField(Guid? PatternId) : Field
{
    public override string? FindError() => PatternId is null ? "Choose a pattern." : null;
}

/// <summary>The values of other fields, joined.</summary>
public record ConcatenationField(string?[]? Fields, string? Delimiter) : Field
{
    public override Field Clean() => (ConcatenationField)base.Clean() with
    {
        Fields = [.. (Fields ?? []).Select(name => name?.Trim() ?? "")],
        Delimiter = Delimiter ?? "",
    };

    public override string? FindError() =>
        Fields is not { Length: >= 2 } ? "Choose at least two fields to join."
        : !Pattern.Delimiters.Contains(Delimiter) ? "Choose one of the delimiters."
        : null;
}

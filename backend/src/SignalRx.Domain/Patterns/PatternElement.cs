using System.Text.Json.Serialization;

namespace SignalRx.Domain.Patterns;

/// <summary>One part of a tracking code. In JSON, <c>type</c> says which kind it is.</summary>
// Not abstract, so that JSON without a type gives an element with an error instead of an exception.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ConstantElement), "constant")]
[JsonDerivedType(typeof(VariableElement), "variable")]
[JsonDerivedType(typeof(AutoNumberElement), "autoNumber")]
[JsonDerivedType(typeof(DateElement), "date")]
[JsonDerivedType(typeof(RandomElement), "random")]
public record PatternElement
{
    public const int TextMaxLength = 100;

    /// <summary>Without spaces around its text.</summary>
    public virtual PatternElement Clean() => this;

    /// <summary>What is wrong with a clean element, or null.</summary>
    public virtual string? FindError() => "Choose the kind of element.";

    protected static string? FindTextError(string? text, string whenEmpty) =>
        string.IsNullOrEmpty(text) ? whenEmpty
        : text.Length > TextMaxLength ? $"Use {TextMaxLength} characters or fewer."
        : null;
}

/// <summary>The same text in every code.</summary>
public record ConstantElement(string? Value) : PatternElement
{
    public override PatternElement Clean() => new ConstantElement(Value?.Trim());

    public override string? FindError() => FindTextError(Value, "Enter the text.");
}

/// <summary>A value that comes from the submission.</summary>
public record VariableElement(string? Name) : PatternElement
{
    public override PatternElement Clean() => new VariableElement(Name?.Trim());

    public override string? FindError() => FindTextError(Name, "Enter the name of the variable.");
}

/// <summary>A number that goes up by one with every code, with zeros in front up to the number of digits.</summary>
public record AutoNumberElement(int? Start, int? Digits) : PatternElement
{
    public const int MaxStart = 999_999_999;
    public const int MaxDigits = 10;

    public override string? FindError() =>
        Start is null or < 0 or > MaxStart ? "Start at a whole number from 0 to 999999999."
        : Digits is null or < 1 or > MaxDigits ? $"Use 1 to {MaxDigits} digits."
        : null;
}

/// <summary>The date on which the code is made.</summary>
public record DateElement(string? Format) : PatternElement
{
    public static readonly IReadOnlyList<string> Formats =
        ["yyyyMMdd", "yyyy-MM-dd", "MMddyyyy", "ddMMyyyy", "yyMMdd", "yyyyMM", "yyyy"];

    public override string? FindError() => Formats.Contains(Format) ? null : "Choose a date format.";
}

public enum RandomCharacters
{
    LettersAndDigits,
    Letters,
    Digits,
}

/// <summary>Characters chosen at random for every code.</summary>
public record RandomElement(int? Length, RandomCharacters Characters) : PatternElement
{
    public const int MaxLength = 32;

    public override string? FindError() =>
        Length is null or < 1 or > MaxLength ? $"Use 1 to {MaxLength} characters." : null;
}

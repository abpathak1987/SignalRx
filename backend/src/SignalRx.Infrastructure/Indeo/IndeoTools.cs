using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic.Models.Beta.Messages;

namespace SignalRx.Infrastructure.Indeo;

/// <summary>
/// What the assistant can do with one kind of element, for one question of one workspace. It can read and offer drafts.
/// On purpose, no tool saves or deletes.
/// </summary>
public abstract class IndeoTools
{
    protected static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
        AllowOutOfOrderMetadataProperties = true,
    };

    /// <summary>The draft, once the assistant has offered a valid one.</summary>
    public IndeoAnswer? Answer { get; protected set; }

    /// <summary>Runs a tool. An error goes back to the model, so that it can correct itself.</summary>
    public static async Task<(string Content, bool IsError)> RunAsync(
        IEnumerable<IndeoTools> tools, BetaToolUseBlock call, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var group in tools)
            {
                if (await group.TryRunAsync(call, cancellationToken) is { } result)
                {
                    return (result, false);
                }
            }

            return ($"There is no tool called {call.Name}.", true);
        }
        catch (ToolException exception)
        {
            return (exception.Message, true);
        }
        catch (JsonException exception)
        {
            return ($"The input is not valid: {exception.Message}", true);
        }
    }

    /// <summary>The result of the tool, or null if it is not one of these.</summary>
    protected abstract Task<string?> TryRunAsync(BetaToolUseBlock call, CancellationToken cancellationToken);

    protected static T Read<T>(BetaToolUseBlock call) => JsonSerializer.SerializeToElement(call.Input).Deserialize<T>(Json)!;

    /// <param name="strict">
    /// Whether the API guarantees that the input matches the schema. The API refuses requests whose strict schemas are too
    /// complex together, so the largest tools are not strict; their input is checked here instead.
    /// </param>
    protected static BetaToolUnion Define(string name, string description, string properties, bool strict = true)
    {
        var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(properties)!;
        return new BetaTool
        {
            Name = name,
            Description = description,
            Strict = strict,
            InputSchema = InputSchema.FromRawUnchecked(new Dictionary<string, JsonElement>
            {
                ["type"] = JsonSerializer.SerializeToElement("object"),
                ["properties"] = JsonSerializer.SerializeToElement(parsed),
                ["required"] = JsonSerializer.SerializeToElement(parsed.Keys),
                ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
            }),
        };
    }

    protected sealed class ToolException(string message) : Exception(message);
}

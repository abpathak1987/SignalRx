using SignalRx.Domain.Accounts;

namespace SignalRx.Domain.Indeo;

/// <summary>A record of what someone asked the assistant. Also counts towards the client's daily limit.</summary>
public class IndeoRequest
{
    public const int QuestionMaxLength = 20_000;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid WorkspaceId { get; init; }

    public Guid UserId { get; init; }

    public User User { get; init; } = null!;

    public DateTime AskedAt { get; init; }

    public required string Question { get; init; }

    /// <summary>Null if there was no answer, because of an error for example.</summary>
    public string? Answer { get; set; }

    /// <summary>The name of what the assistant drafted, if anything. Whether it was saved is up to the user.</summary>
    public string? DraftedName { get; set; }

    public required string Model { get; init; }

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace SignalRx.Api.Controllers;

/// <summary>The records to delete from an overview.</summary>
public class DeleteRequest
{
    [Required, MinLength(1), MaxLength(1000)]
    public Guid[] Ids { get; init; } = [];
}

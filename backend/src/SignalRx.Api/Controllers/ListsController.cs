using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Lists;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Controllers;

public record ListResponse(
    Guid Id, string Name, string? Description, ListType Type,
    string CreatedBy, DateTime CreatedAt, string UpdatedBy, DateTime UpdatedAt);

public class UpdateListRequest
{
    [Required(ErrorMessage = "Enter a name."), MaxLength(ValueList.NameMaxLength, ErrorMessage = "Use 150 characters or fewer.")]
    public string Name { get; init; } = "";

    [MaxLength(ValueList.DescriptionMaxLength, ErrorMessage = "Use 500 characters or fewer.")]
    public string? Description { get; init; }
}

public class CreateListRequest : UpdateListRequest
{
    [Required(ErrorMessage = "Choose a type.")]
    public ListType? Type { get; init; }
}

public class DeleteListsRequest
{
    [Required, MinLength(1), MaxLength(1000)]
    public Guid[] Ids { get; init; } = [];
}

/// <summary>The lists in the admin's own workspace.</summary>
[ApiController]
[Route("api/lists")]
[Authorize(Policy = AdminOnly.Policy)]
public class ListsController(CurrentUser currentUser, SignalRxDbContext db) : ControllerBase
{
    private static readonly Expression<Func<ValueList, ListResponse>> ToResponse = list => new ListResponse(
        list.Id, list.Name, list.Description, list.Type,
        list.CreatedBy.Name, list.CreatedAt, list.UpdatedBy.Name, list.UpdatedAt);

    /// <summary>All lists, the most recently updated first. The page filters and sorts them itself.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<ListResponse>> GetAll(CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        return await db.Lists.Where(list => list.WorkspaceId == user.WorkspaceId)
            .OrderByDescending(list => list.UpdatedAt).ThenBy(list => list.Id)
            .Select(ToResponse).ToListAsync(cancellationToken);
    }

    [HttpPost]
    public async Task<ActionResult<ListResponse>> Create(CreateListRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var now = DateTime.UtcNow;
        var list = new ValueList
        {
            WorkspaceId = user.WorkspaceId,
            Name = request.Name.Trim(),
            Description = TrimToNull(request.Description),
            Type = request.Type!.Value,
            CreatedById = user.Id,
            CreatedAt = now,
            UpdatedById = user.Id,
            UpdatedAt = now,
        };
        db.Add(list);
        return await SaveAsync(list, StatusCodes.Status201Created, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ListResponse>> Update(Guid id, UpdateListRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var list = await db.Lists.SingleOrDefaultAsync(l => l.Id == id && l.WorkspaceId == user.WorkspaceId, cancellationToken);
        if (list is null)
        {
            return NotFound();
        }

        list.Name = request.Name.Trim();
        list.Description = TrimToNull(request.Description);
        list.UpdatedById = user.Id;
        list.UpdatedAt = DateTime.UtcNow;
        return await SaveAsync(list, StatusCodes.Status200OK, cancellationToken);
    }

    /// <summary>Deletes one or more lists. Ids that are already gone, or not in this workspace, are ignored.</summary>
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(DeleteListsRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        await db.Lists.Where(list => list.WorkspaceId == user.WorkspaceId && request.Ids.Contains(list.Id))
            .ExecuteDeleteAsync(cancellationToken);
        return NoContent();
    }

    private async Task<ActionResult<ListResponse>> SaveAsync(ValueList list, int status, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "A list with this name already exists.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound(); // deleted a moment ago
        }

        return StatusCode(status, await db.Lists.Where(l => l.Id == list.Id).Select(ToResponse).SingleAsync(cancellationToken));
    }

    private static string? TrimToNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

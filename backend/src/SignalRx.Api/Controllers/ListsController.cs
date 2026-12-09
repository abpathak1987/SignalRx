using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Lists;
using SignalRx.Infrastructure.FieldSets;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Controllers;

/// <param name="FieldSets">The names of the field sets that use the list.</param>
public record ListResponse(
    Guid Id, string Name, string? Description, ListType Type,
    string CreatedBy, DateTime CreatedAt, string UpdatedBy, DateTime UpdatedAt,
    IReadOnlyList<string> FieldSets);

/// <summary>A list with its values.</summary>
public record ListDetailsResponse(
    Guid Id, string Name, string? Description, ListType Type,
    string CreatedBy, DateTime CreatedAt, string UpdatedBy, DateTime UpdatedAt,
    IReadOnlyList<string> Columns, string[][] Rows);

public abstract class SaveListRequest
{
    [Required(ErrorMessage = "Enter a name."), MaxLength(ValueList.NameMaxLength, ErrorMessage = "Use 150 characters or fewer.")]
    public string Name { get; init; } = "";

    [MaxLength(ValueList.DescriptionMaxLength, ErrorMessage = "Use 500 characters or fewer.")]
    public string? Description { get; init; }

    [Required]
    public string?[] Columns { get; init; } = [];

    /// <summary>The values by row, in the order of the columns. Empty rows are left out of the list.</summary>
    [Required]
    public string?[]?[] Rows { get; init; } = [];
}

public class CreateListRequest : SaveListRequest
{
    [Required(ErrorMessage = "Choose a type.")]
    public ListType? Type { get; init; }
}

public class UpdateListRequest : SaveListRequest
{
    /// <summary>The list's <c>updatedAt</c> when it was read, so that nobody overwrites a change they have not seen.</summary>
    [Required]
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>The lists in the admin's own workspace. Powered lists have the same endpoints at their own address.</summary>
[ApiController]
[Route("api/lists")]
[Authorize(Policy = AdminOnly.Policy)]
public class ListsController(CurrentUser currentUser, SignalRxDbContext db) : ControllerBase
{
    protected virtual ListKind Kind => ListKind.Standard;

    private static readonly Expression<Func<ValueList, ListDetailsResponse>> ToDetails = list => new ListDetailsResponse(
        list.Id, list.Name, list.Description, list.Type,
        list.CreatedBy.Name, list.CreatedAt, list.UpdatedBy.Name, list.UpdatedAt,
        list.Columns, list.Rows);

    /// <summary>All lists without their values, the most recently updated first. The page filters and sorts them itself.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<ListResponse>> GetAll(CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var lists = await ListsOf(user)
            .OrderByDescending(list => list.UpdatedAt).ThenBy(list => list.Id)
            .Select(list => new
            {
                list.Id,
                list.Name,
                list.Description,
                list.Type,
                CreatedBy = list.CreatedBy.Name,
                list.CreatedAt,
                UpdatedBy = list.UpdatedBy.Name,
                list.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
        var usage = await FieldSetUsage.ReadAsync(db, user.WorkspaceId, cancellationToken);
        return
        [
            .. lists.Select(list => new ListResponse(
                list.Id, list.Name, list.Description, list.Type,
                list.CreatedBy, list.CreatedAt, list.UpdatedBy, list.UpdatedAt, usage.OfList(list.Id))),
        ];
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ListDetailsResponse>> Get(Guid id)
    {
        var user = (await currentUser.FindAsync())!;
        var list = ReadDetails(ListsOf(user), id);
        return list is null ? NotFound() : list;
    }

    [HttpPost]
    public async Task<ActionResult<ListDetailsResponse>> Create(CreateListRequest request, CancellationToken cancellationToken)
    {
        var values = ListValues.Clean(request.Type!.Value, request.Columns, request.Rows);
        if (AddErrors(values))
        {
            return ValidationProblem();
        }

        var user = (await currentUser.FindAsync())!;
        var now = DateTime.UtcNow;
        var list = new ValueList
        {
            WorkspaceId = user.WorkspaceId,
            Kind = Kind,
            Name = request.Name.Trim(),
            Description = TrimToNull(request.Description),
            Type = request.Type.Value,
            Columns = values.Columns,
            Rows = values.Rows,
            CreatedById = user.Id,
            CreatedAt = now,
            UpdatedById = user.Id,
            UpdatedAt = now,
        };
        db.Add(list);
        return await SaveAsync(list, StatusCodes.Status201Created, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ListDetailsResponse>> Update(Guid id, UpdateListRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var list = await ListsOf(user).SingleOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (list is null)
        {
            return NotFound();
        }

        var values = ListValues.Clean(list.Type, request.Columns, request.Rows);
        if (AddErrors(values))
        {
            return ValidationProblem();
        }

        if (list.UpdatedAt != request.UpdatedAt!.Value.ToUniversalTime())
        {
            return ChangedByOther();
        }

        list.Name = request.Name.Trim();
        list.Description = TrimToNull(request.Description);
        list.Columns = values.Columns;
        list.Rows = values.Rows;
        list.UpdatedById = user.Id;
        list.UpdatedAt = DateTime.UtcNow;
        return await SaveAsync(list, StatusCodes.Status200OK, cancellationToken);
    }

    /// <summary>
    /// Deletes one or more lists, unless a field set uses one of them. Ids that are already gone, or not in this workspace and
    /// section, are ignored.
    /// </summary>
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(DeleteRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var usage = await FieldSetUsage.ReadAsync(db, user.WorkspaceId, cancellationToken);
        var used = await ListsOf(user).Where(list => request.Ids.Contains(list.Id)).Select(list => new { list.Id, list.Name })
            .ToListAsync(cancellationToken);
        if (used.FirstOrDefault(list => usage.OfList(list.Id).Count > 0) is { } inUse)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"“{inUse.Name}” is used in the field set “{usage.OfList(inUse.Id)[0]}”. Remove it from there first.");
        }

        await ListsOf(user).Where(list => request.Ids.Contains(list.Id))
            .ExecuteDeleteAsync(cancellationToken);
        return NoContent();
    }

    private IQueryable<ValueList> ListsOf(User user)
    {
        var kind = Kind;
        return db.Lists.Where(list => list.WorkspaceId == user.WorkspaceId && list.Kind == kind);
    }

    // Not async on purpose: SqlClient takes seconds to read a value of several megabytes asynchronously.
    private static ListDetailsResponse? ReadDetails(IQueryable<ValueList> lists, Guid id) =>
        lists.Where(list => list.Id == id).Select(ToDetails).SingleOrDefault();

    private async Task<ActionResult<ListDetailsResponse>> SaveAsync(ValueList list, int status, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: $"A {(Kind == ListKind.Powered ? "powered list" : "list")} with this name already exists.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return ChangedByOther(); // a moment ago
        }

        return StatusCode(status, ReadDetails(db.Lists, list.Id));
    }

    private ObjectResult ChangedByOther() => Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Someone else has changed this list since you opened it. Open it again to see their version.");

    private bool AddErrors(ListValues values)
    {
        foreach (var (field, message) in values.Errors)
        {
            ModelState.AddModelError(field, message);
        }

        return values.Errors.Count > 0;
    }

    private static string? TrimToNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

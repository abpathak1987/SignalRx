using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.FieldSets;
using SignalRx.Domain.Lists;
using SignalRx.Infrastructure.FieldSets;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Controllers;

/// <summary>A list that a field set uses.</summary>
public record FieldSetListResponse(Guid Id, ListKind Kind, string Name);

public record FieldSetResponse(
    Guid Id, string Name, string? Description,
    string CreatedBy, DateTime CreatedAt, string UpdatedBy, DateTime UpdatedAt,
    int FieldCount, IReadOnlyList<FieldSetListResponse> Lists);

public record FieldSetDetailsResponse(
    Guid Id, string Name, string? Description,
    string CreatedBy, DateTime CreatedAt, string UpdatedBy, DateTime UpdatedAt,
    Field[] Fields);

/// <summary>A list that a field can use, with its columns.</summary>
public record FieldListOption(Guid Id, ListKind Kind, string Name, IReadOnlyList<string> Columns);

public record FieldPatternOption(Guid Id, string Name);

/// <summary>What fields can refer to.</summary>
public record FieldOptionsResponse(IReadOnlyList<FieldListOption> Lists, IReadOnlyList<FieldPatternOption> Patterns);

public class CreateFieldSetRequest
{
    [Required(ErrorMessage = "Enter a name."), MaxLength(FieldSet.NameMaxLength, ErrorMessage = "Use 150 characters or fewer.")]
    public string Name { get; init; } = "";

    [MaxLength(FieldSet.DescriptionMaxLength, ErrorMessage = "Use 500 characters or fewer.")]
    public string? Description { get; init; }

    /// <summary>In the order of the dataset's columns.</summary>
    [Required]
    public Field?[] Fields { get; init; } = [];
}

public class UpdateFieldSetRequest : CreateFieldSetRequest
{
    /// <summary>The field set's <c>updatedAt</c> when it was read, so that nobody overwrites a change they have not seen.</summary>
    [Required]
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>The field sets in the admin's own workspace.</summary>
[ApiController]
[Route("api/field-sets")]
[Authorize(Policy = AdminOnly.Policy)]
public class FieldSetsController(CurrentUser currentUser, SignalRxDbContext db) : ControllerBase
{
    private static readonly Expression<Func<FieldSet, FieldSetDetailsResponse>> ToDetails = set => new FieldSetDetailsResponse(
        set.Id, set.Name, set.Description,
        set.CreatedBy.Name, set.CreatedAt, set.UpdatedBy.Name, set.UpdatedAt, set.Fields);

    /// <summary>All field sets with the lists they use, the most recently updated first.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<FieldSetResponse>> GetAll(CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var sets = await FieldSetsOf(user)
            .OrderByDescending(set => set.UpdatedAt).ThenBy(set => set.Id)
            .Select(set => new
            {
                set.Id,
                set.Name,
                set.Description,
                set.Fields,
                CreatedBy = set.CreatedBy.Name,
                set.CreatedAt,
                UpdatedBy = set.UpdatedBy.Name,
                set.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
        var lists = await db.Lists.Where(list => list.WorkspaceId == user.WorkspaceId)
            .Select(list => new FieldSetListResponse(list.Id, list.Kind, list.Name))
            .ToDictionaryAsync(list => list.Id, cancellationToken);
        return
        [
            .. sets.Select(set => new FieldSetResponse(
                set.Id, set.Name, set.Description, set.CreatedBy, set.CreatedAt, set.UpdatedBy, set.UpdatedAt,
                set.Fields.Length,
                [.. set.Fields.OfType<ListField>().Select(field => lists.GetValueOrDefault(field.ListId!.Value))
                    .OfType<FieldSetListResponse>().DistinctBy(list => list.Id).OrderBy(list => list.Name)])),
        ];
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FieldSetDetailsResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var set = await FieldSetsOf(user).Where(s => s.Id == id).Select(ToDetails).SingleOrDefaultAsync(cancellationToken);
        return set is null ? NotFound() : set;
    }

    /// <summary>The lists, with their columns, and patterns that fields can use.</summary>
    [HttpGet("options")]
    public async Task<FieldOptionsResponse> GetOptions(CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var lists = await db.Lists.Where(list => list.WorkspaceId == user.WorkspaceId).OrderBy(list => list.Name)
            .Select(list => new FieldListOption(list.Id, list.Kind, list.Name, list.Columns)).ToListAsync(cancellationToken);
        var patterns = await db.Patterns.Where(pattern => pattern.WorkspaceId == user.WorkspaceId).OrderBy(pattern => pattern.Name)
            .Select(pattern => new FieldPatternOption(pattern.Id, pattern.Name)).ToListAsync(cancellationToken);
        return new(lists, patterns);
    }

    [HttpPost]
    public async Task<ActionResult<FieldSetDetailsResponse>> Create(CreateFieldSetRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var fields = await CleanFieldsAsync(user, request, cancellationToken);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        var now = DateTime.UtcNow;
        var set = new FieldSet
        {
            WorkspaceId = user.WorkspaceId,
            Name = request.Name.Trim(),
            Description = TrimToNull(request.Description),
            Fields = fields,
            CreatedById = user.Id,
            CreatedAt = now,
            UpdatedById = user.Id,
            UpdatedAt = now,
        };
        db.Add(set);
        return await SaveAsync(set, StatusCodes.Status201Created, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FieldSetDetailsResponse>> Update(Guid id, UpdateFieldSetRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var set = await FieldSetsOf(user).SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (set is null)
        {
            return NotFound();
        }

        var fields = await CleanFieldsAsync(user, request, cancellationToken);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        if (set.UpdatedAt != request.UpdatedAt!.Value.ToUniversalTime())
        {
            return ChangedByOther();
        }

        set.Name = request.Name.Trim();
        set.Description = TrimToNull(request.Description);
        set.Fields = fields;
        set.UpdatedById = user.Id;
        set.UpdatedAt = DateTime.UtcNow;
        return await SaveAsync(set, StatusCodes.Status200OK, cancellationToken);
    }

    /// <summary>Deletes one or more field sets. Ids that are already gone, or not in this workspace, are ignored.</summary>
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(DeleteRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        await FieldSetsOf(user).Where(set => request.Ids.Contains(set.Id)).ExecuteDeleteAsync(cancellationToken);
        return NoContent();
    }

    private IQueryable<FieldSet> FieldSetsOf(User user) => db.FieldSets.Where(set => set.WorkspaceId == user.WorkspaceId);

    /// <summary>Tidies the fields, and adds what is wrong with them to the model state.</summary>
    private async Task<Field[]> CleanFieldsAsync(User user, CreateFieldSetRequest request, CancellationToken cancellationToken)
    {
        var content = await FieldSetChecks.CleanAsync(db, user.WorkspaceId, request.Fields, cancellationToken);
        foreach (var (field, message) in content.Errors)
        {
            ModelState.AddModelError(field, message);
        }

        return content.Fields;
    }

    private async Task<ActionResult<FieldSetDetailsResponse>> SaveAsync(FieldSet set, int status, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "A field set with this name already exists.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return ChangedByOther(); // a moment ago
        }

        return StatusCode(status, await db.FieldSets.Where(s => s.Id == set.Id).Select(ToDetails).SingleAsync(cancellationToken));
    }

    private ObjectResult ChangedByOther() => Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Someone else has changed this field set since you opened it. Open it again to see their version.");

    private static string? TrimToNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

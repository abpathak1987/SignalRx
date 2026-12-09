using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.Patterns;
using SignalRx.Infrastructure.FieldSets;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Controllers;

public record PatternResponse(Guid Id, string Name, string? Description, DateTime UpdatedAt);

/// <summary>A pattern with everything that decides its codes.</summary>
public record PatternDetailsResponse(
    Guid Id, string Name, string? Description, DateTime UpdatedAt,
    PatternElement[] Elements, string Delimiter, bool IsUnlocked, bool RequiresUniqueness);

public class CreatePatternRequest
{
    [Required(ErrorMessage = "Enter a name."), MaxLength(Pattern.NameMaxLength, ErrorMessage = "Use 150 characters or fewer.")]
    public string Name { get; init; } = "";

    [MaxLength(Pattern.DescriptionMaxLength, ErrorMessage = "Use 500 characters or fewer.")]
    public string? Description { get; init; }

    [Required]
    public PatternElement?[] Elements { get; init; } = [];

    /// <summary>What stands between the elements. Empty or left out for nothing.</summary>
    public string? Delimiter { get; init; }

    public bool IsUnlocked { get; init; }

    public bool RequiresUniqueness { get; init; }
}

public class UpdatePatternRequest : CreatePatternRequest
{
    /// <summary>The pattern's <c>updatedAt</c> when it was read, so that nobody overwrites a change they have not seen.</summary>
    [Required]
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>The patterns in the admin's own workspace.</summary>
[ApiController]
[Route("api/patterns")]
[Authorize(Policy = AdminOnly.Policy)]
public class PatternsController(CurrentUser currentUser, SignalRxDbContext db) : ControllerBase
{
    private static readonly Expression<Func<Pattern, PatternDetailsResponse>> ToDetails = pattern => new PatternDetailsResponse(
        pattern.Id, pattern.Name, pattern.Description, pattern.UpdatedAt,
        pattern.Elements, pattern.Delimiter, pattern.IsUnlocked, pattern.RequiresUniqueness);

    /// <summary>All patterns, the most recently updated first. The page filters and sorts them itself.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<PatternResponse>> GetAll(CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        return await PatternsOf(user)
            .OrderByDescending(pattern => pattern.UpdatedAt).ThenBy(pattern => pattern.Id)
            .Select(pattern => new PatternResponse(pattern.Id, pattern.Name, pattern.Description, pattern.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PatternDetailsResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var pattern = await PatternsOf(user).Where(p => p.Id == id).Select(ToDetails).SingleOrDefaultAsync(cancellationToken);
        return pattern is null ? NotFound() : pattern;
    }

    [HttpPost]
    public async Task<ActionResult<PatternDetailsResponse>> Create(CreatePatternRequest request, CancellationToken cancellationToken)
    {
        var elements = CleanElements(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        var user = (await currentUser.FindAsync())!;
        var now = DateTime.UtcNow;
        var pattern = new Pattern
        {
            WorkspaceId = user.WorkspaceId,
            Name = request.Name.Trim(),
            Description = TrimToNull(request.Description),
            Elements = elements,
            Delimiter = request.Delimiter ?? "",
            IsUnlocked = request.IsUnlocked,
            RequiresUniqueness = request.RequiresUniqueness,
            CreatedById = user.Id,
            CreatedAt = now,
            UpdatedById = user.Id,
            UpdatedAt = now,
        };
        db.Add(pattern);
        return await SaveAsync(pattern, StatusCodes.Status201Created, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PatternDetailsResponse>> Update(Guid id, UpdatePatternRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var pattern = await PatternsOf(user).SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (pattern is null)
        {
            return NotFound();
        }

        var elements = CleanElements(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        if (pattern.UpdatedAt != request.UpdatedAt!.Value.ToUniversalTime())
        {
            return ChangedByOther();
        }

        pattern.Name = request.Name.Trim();
        pattern.Description = TrimToNull(request.Description);
        pattern.Elements = elements;
        pattern.Delimiter = request.Delimiter ?? "";
        pattern.IsUnlocked = request.IsUnlocked;
        pattern.RequiresUniqueness = request.RequiresUniqueness;
        pattern.UpdatedById = user.Id;
        pattern.UpdatedAt = DateTime.UtcNow;
        return await SaveAsync(pattern, StatusCodes.Status200OK, cancellationToken);
    }

    /// <summary>
    /// Deletes one or more patterns, unless a field set uses one of them. Ids that are already gone, or not in this
    /// workspace, are ignored.
    /// </summary>
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(DeleteRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        var usage = await FieldSetUsage.ReadAsync(db, user.WorkspaceId, cancellationToken);
        var patterns = await PatternsOf(user).Where(pattern => request.Ids.Contains(pattern.Id))
            .Select(pattern => new { pattern.Id, pattern.Name }).ToListAsync(cancellationToken);
        if (patterns.FirstOrDefault(pattern => usage.OfPattern(pattern.Id).Count > 0) is { } inUse)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"“{inUse.Name}” is used in the field set “{usage.OfPattern(inUse.Id)[0]}”. Remove it from there first.");
        }

        await PatternsOf(user).Where(pattern => request.Ids.Contains(pattern.Id)).ExecuteDeleteAsync(cancellationToken);
        return NoContent();
    }

    private IQueryable<Pattern> PatternsOf(User user) => db.Patterns.Where(pattern => pattern.WorkspaceId == user.WorkspaceId);

    /// <summary>Tidies the elements, and adds what is wrong with them or the delimiter to the model state.</summary>
    private PatternElement[] CleanElements(CreatePatternRequest request)
    {
        var content = PatternContent.Clean(request.Elements, request.Delimiter);
        foreach (var (field, message) in content.Errors)
        {
            ModelState.AddModelError(field, message);
        }

        return content.Elements;
    }

    private async Task<ActionResult<PatternDetailsResponse>> SaveAsync(Pattern pattern, int status, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "A pattern with this name already exists.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return ChangedByOther(); // a moment ago
        }

        return StatusCode(status, await db.Patterns.Where(p => p.Id == pattern.Id).Select(ToDetails).SingleAsync(cancellationToken));
    }

    private ObjectResult ChangedByOther() => Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Someone else has changed this pattern since you opened it. Open it again to see their version.");

    private static string? TrimToNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

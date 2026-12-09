using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SignalRx.Api.Clients;
using SignalRx.Domain.Accounts;
using SignalRx.Domain.FieldSets;
using SignalRx.Domain.Indeo;
using SignalRx.Domain.Lists;
using SignalRx.Domain.Patterns;
using SignalRx.Infrastructure.Indeo;

namespace SignalRx.Api.Controllers;

/// <param name="IsEnabled">Whether the client wants the assistant.</param>
/// <param name="IsConnected">Whether the server has a key for the Claude API.</param>
public record IndeoStatusResponse(bool IsEnabled, bool IsConnected);

/// <summary>A list on the list page: what the user has open, or what the assistant offers.</summary>
public class IndeoListModel
{
    /// <summary>Null if the list was never saved.</summary>
    public Guid? Id { get; init; }

    public ListKind Kind { get; init; }

    public string? Name { get; init; }

    public string? Description { get; init; }

    public ListType Type { get; init; }

    [Required, MaxLength(ValueList.MaxColumns)]
    public string?[] Columns { get; init; } = [];

    [Required, MaxLength(ValueList.MaxRows)]
    public string?[]?[] Rows { get; init; } = [];

    /// <summary>In an answer: the saved version that the draft is based on, if it is not based on the open list.</summary>
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>A pattern on the pattern page: what the user has open, or what the assistant offers.</summary>
public class IndeoPatternModel
{
    /// <summary>Null if the pattern was never saved.</summary>
    public Guid? Id { get; init; }

    public string? Name { get; init; }

    public string? Description { get; init; }

    [Required, MaxLength(Pattern.MaxElements)]
    public PatternElement?[] Elements { get; init; } = [];

    public string? Delimiter { get; init; }

    public bool IsUnlocked { get; init; }

    public bool RequiresUniqueness { get; init; }

    /// <summary>In an answer: the saved version that the draft is based on, if it is not based on the open pattern.</summary>
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>A field set on the field set page: what the user has open, or what the assistant offers.</summary>
public class IndeoFieldSetModel
{
    /// <summary>Null if the field set was never saved.</summary>
    public Guid? Id { get; init; }

    public string? Name { get; init; }

    public string? Description { get; init; }

    [Required, MaxLength(FieldSet.MaxFields)]
    public Field?[] Fields { get; init; } = [];

    /// <summary>In an answer: the saved version that the draft is based on, if it is not based on the open field set.</summary>
    public DateTime? UpdatedAt { get; init; }
}

public class IndeoTurnModel
{
    [Required, MaxLength(IndeoRequest.QuestionMaxLength)]
    public string Question { get; init; } = "";

    [Required, MaxLength(IndeoRequest.QuestionMaxLength)]
    public string Answer { get; init; } = "";
}

public class AskIndeoRequest
{
    [Required(ErrorMessage = "Enter a question."), MaxLength(IndeoRequest.QuestionMaxLength, ErrorMessage = "Use 20,000 characters or fewer.")]
    public string Question { get; init; } = "";

    /// <summary>The conversation so far. The server does not keep it.</summary>
    [MaxLength(10)]
    public IndeoTurnModel[] Earlier { get; init; } = [];

    /// <summary>The list that the user has open, with changes that are not saved yet.</summary>
    public IndeoListModel? OpenList { get; init; }

    /// <summary>The same for a pattern. At most one of them is open.</summary>
    public IndeoPatternModel? OpenPattern { get; init; }

    public IndeoFieldSetModel? OpenFieldSet { get; init; }
}

/// <summary>An answer, with at most one draft for the user to check and save. Nothing is saved yet.</summary>
/// <param name="IsNew">Whether the draft is something new, rather than a change to what exists.</param>
public record AskIndeoResponse(string Answer, bool IsNew, IndeoListModel? List, IndeoPatternModel? Pattern, IndeoFieldSetModel? FieldSet);

/// <summary>The assistant. It only drafts: the user saves with the normal endpoints.</summary>
[ApiController]
[Route("api/indeo")]
[Authorize(Policy = AdminOnly.Policy)]
public class IndeoController(CurrentUser currentUser, ClientDirectory clients, IndeoOptions options, IndeoAgent agent) : ControllerBase
{
    [HttpGet]
    public async Task<IndeoStatusResponse> Status() =>
        new(IsEnabled((await currentUser.FindAsync())!), options.IsConnected);

    [HttpPost]
    public async Task<ActionResult<AskIndeoResponse>> Ask(AskIndeoRequest request, CancellationToken cancellationToken)
    {
        var user = (await currentUser.FindAsync())!;
        if (!IsEnabled(user))
        {
            return NotFound();
        }

        if (!options.IsConnected)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Indeo is not connected yet.");
        }

        try
        {
            var answer = await agent.AskAsync(
                user, request.Question.Trim(),
                [.. request.Earlier.Select(turn => new IndeoTurn(turn.Question, turn.Answer))],
                ToList(request.OpenList), ToPattern(request.OpenPattern), ToFieldSet(request.OpenFieldSet), cancellationToken);
            return new AskIndeoResponse(answer.Text, answer.IsNew, ToModel(answer.List), ToModel(answer.Pattern), ToModel(answer.FieldSet));
        }
        catch (IndeoException exception)
        {
            return Problem(
                statusCode: exception.IsLimit ? StatusCodes.Status429TooManyRequests : StatusCodes.Status503ServiceUnavailable,
                title: exception.Message);
        }
    }

    private bool IsEnabled(User user) => clients.Find(user.Workspace.Slug)?.HasIndeo == true;

    private static IndeoList? ToList(IndeoListModel? model) => model is null ? null : new(
        model.Id, model.Kind, model.Name ?? "", model.Description, model.Type,
        [.. model.Columns.Select(name => name ?? "")],
        [.. model.Rows.Select(row => (row ?? []).Select(value => value ?? "").ToArray())]);

    private static IndeoPattern? ToPattern(IndeoPatternModel? model) => model is null ? null : new(
        model.Id, model.Name ?? "", model.Description, [.. model.Elements.Select(element => element ?? new())],
        model.Delimiter ?? "", model.IsUnlocked, model.RequiresUniqueness);

    private static IndeoFieldSet? ToFieldSet(IndeoFieldSetModel? model) => model is null ? null : new(
        model.Id, model.Name ?? "", model.Description, [.. model.Fields.Select(field => field ?? new())]);

    private static IndeoFieldSetModel? ToModel(IndeoFieldSet? set) => set is null ? null : new()
    {
        Id = set.Id,
        Name = set.Name,
        Description = set.Description,
        Fields = set.Fields,
        UpdatedAt = set.UpdatedAt,
    };

    private static IndeoPatternModel? ToModel(IndeoPattern? pattern) => pattern is null ? null : new()
    {
        Id = pattern.Id,
        Name = pattern.Name,
        Description = pattern.Description,
        Elements = pattern.Elements,
        Delimiter = pattern.Delimiter,
        IsUnlocked = pattern.IsUnlocked,
        RequiresUniqueness = pattern.RequiresUniqueness,
        UpdatedAt = pattern.UpdatedAt,
    };

    private static IndeoListModel? ToModel(IndeoList? list) => list is null ? null : new()
    {
        Id = list.Id,
        Kind = list.Kind,
        Name = list.Name,
        Description = list.Description,
        Type = list.Type,
        Columns = [.. list.Columns],
        Rows = list.Rows,
        UpdatedAt = list.UpdatedAt,
    };
}

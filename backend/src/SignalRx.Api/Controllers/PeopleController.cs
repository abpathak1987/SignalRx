using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Controllers;

public record MemberResponse(Guid Id, string Name, string Email, Role Role);

public record InvitationResponse(Guid Id, string Email, Role Role, DateTime ExpiresAt);

public record PeopleResponse(IReadOnlyList<MemberResponse> Members, IReadOnlyList<InvitationResponse> Invitations);

/// <param name="Token">Goes into the link: /invite#token. It is not available again.</param>
public record NewInvitationResponse(Guid Id, string Email, Role Role, DateTime ExpiresAt, string Token);

public class InviteRequest
{
    [Required(ErrorMessage = "Enter an email."), EmailAddress(ErrorMessage = "Enter a valid email."), MaxLength(User.EmailMaxLength)]
    public string Email { get; init; } = "";

    public Role Role { get; init; } = Role.Member;
}

/// <summary>The people in the admin's own workspace, and those invited to it.</summary>
[ApiController]
[Route("api/people")]
[Authorize(Policy = AdminOnly.Policy)]
public class PeopleController(CurrentUser currentUser, InvitationService invitations, SignalRxDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<PeopleResponse> List(CancellationToken cancellationToken)
    {
        var workspaceId = (await currentUser.FindAsync())!.WorkspaceId;
        var now = DateTime.UtcNow;
        return new PeopleResponse(
            await db.Users.Where(u => u.WorkspaceId == workspaceId).OrderBy(u => u.Name).ThenBy(u => u.Id)
                .Select(u => new MemberResponse(u.Id, u.Name, u.Email, u.Role)).ToListAsync(cancellationToken),
            await db.Invitations.Where(i => i.WorkspaceId == workspaceId && i.ExpiresAt > now).OrderBy(i => i.Email)
                .Select(i => new InvitationResponse(i.Id, i.Email, i.Role, i.ExpiresAt)).ToListAsync(cancellationToken));
    }

    [HttpPost("invitations")]
    public async Task<ActionResult<NewInvitationResponse>> Invite(InviteRequest request, CancellationToken cancellationToken)
    {
        var workspace = (await currentUser.FindAsync())!.Workspace;
        if (await invitations.CreateAsync(workspace, request.Email, request.Role, cancellationToken) is not var (invitation, token))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "This person is already in your workspace.");
        }

        return StatusCode(
            StatusCodes.Status201Created,
            new NewInvitationResponse(invitation.Id, invitation.Email, invitation.Role, invitation.ExpiresAt, token));
    }

    [HttpDelete("invitations/{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken) =>
        await invitations.RevokeAsync((await currentUser.FindAsync())!.WorkspaceId, id, cancellationToken) ? NoContent() : NotFound();
}

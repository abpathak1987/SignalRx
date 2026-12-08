using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SignalRx.Api.Clients;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;

namespace SignalRx.Api.Controllers;

public class InvitationRequest
{
    [Required, MaxLength(100)]
    public string Token { get; init; } = "";
}

/// <param name="HasSso">Whether the person can accept with their company login at this address.</param>
public record InvitationDetailsResponse(string WorkspaceName, string Email, bool HasSso);

public class SignUpRequest : InvitationRequest
{
    [Required(ErrorMessage = "Enter your name."), MaxLength(User.NameMaxLength)]
    public string Name { get; init; } = "";

    [Required(ErrorMessage = "Choose a password."), StringLength(128, MinimumLength = 8, ErrorMessage = "Use 8 to 128 characters.")]
    public string Password { get; init; } = "";
}

public class LogInRequest
{
    [Required(ErrorMessage = "Enter your email."), MaxLength(User.EmailMaxLength)]
    public string Email { get; init; } = "";

    [Required(ErrorMessage = "Enter your password."), MaxLength(128)]
    public string Password { get; init; } = "";
}

public record UserResponse(Guid Id, string Name, string Email, Role Role, Guid WorkspaceId, string WorkspaceName, string? WorkspaceIconUrl)
{
    public static UserResponse From(User user, ClientDirectory clients) =>
        new(user.Id, user.Name, user.Email, user.Role, user.WorkspaceId, user.Workspace.Name, clients.Find(user.Workspace.Slug)?.IconUrl);
}

public record ClientResponse(string Name, string? LogoUrl, bool HasSso);

[ApiController]
[Route("api/auth")]
public class AuthController(
    AccountService accounts, InvitationService invitations, ClientDirectory clients, CurrentUser currentUser) : ControllerBase
{
    /// <summary>What the invitation page shows before the person accepts.</summary>
    [AllowAnonymous]
    [HttpPost("invitation")]
    public async Task<ActionResult<InvitationDetailsResponse>> Invitation(InvitationRequest request, CancellationToken cancellationToken)
    {
        if (await invitations.FindAsync(request.Token, cancellationToken) is not { } invitation)
        {
            return InvalidInvitation();
        }

        var client = clients.Find(Request.Host);
        var hasSso = client?.Sso is not null && client.Slug == invitation.Workspace.Slug;
        return new InvitationDetailsResponse(invitation.Workspace.Name, invitation.Email, hasSso);
    }

    [AllowAnonymous]
    [HttpPost("signup")]
    public async Task<ActionResult<UserResponse>> SignUp(SignUpRequest request, CancellationToken cancellationToken)
    {
        var (user, problem) = await accounts.SignUpAsync(request.Token, request.Name, request.Password, cancellationToken);
        if (user is null)
        {
            return problem == SignUpProblem.EmailTaken
                ? Problem(statusCode: StatusCodes.Status409Conflict, title: "An account with this email already exists.")
                : InvalidInvitation();
        }

        await StartSessionAsync(user);
        return StatusCode(StatusCodes.Status201Created, UserResponse.From(user, clients));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<UserResponse>> LogIn(LogInRequest request, CancellationToken cancellationToken)
    {
        var user = await accounts.VerifyAsync(request.Email, request.Password, cancellationToken);
        if (user is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The email or password is incorrect.");
        }

        await StartSessionAsync(user);
        return UserResponse.From(user, clients);
    }

    /// <summary>The client whose address this is, so the login page can show its name and logo.</summary>
    [AllowAnonymous]
    [HttpGet("client")]
    public ActionResult<ClientResponse> Client() =>
        clients.Find(Request.Host) is { } client
            ? new ClientResponse(client.Name, client.LogoUrl, client.Sso is not null)
            : NotFound();

    /// <summary>Sends the browser to the client's identity provider. It comes back to the callback in <see cref="Sso"/>.</summary>
    [AllowAnonymous]
    [HttpGet("sso")]
    public IActionResult LogInWithSso() => ChallengeSso(token: null);

    /// <summary>The same for a person accepting an invitation. A form post, which keeps the token out of server logs.</summary>
    [AllowAnonymous]
    [HttpPost("sso")]
    public IActionResult AcceptWithSso([FromForm] string token) => ChallengeSso(token);

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> LogOut()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me() =>
        await currentUser.FindAsync() is { } user ? UserResponse.From(user, clients) : Unauthorized();

    private IActionResult ChallengeSso(string? token) =>
        clients.Find(Request.Host) is { Sso: not null } client
            ? Challenge(Sso.Properties(token), Sso.Scheme(client))
            : Redirect(Sso.FailedUrl);

    private ObjectResult InvalidInvitation() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "This invitation is no longer valid.");

    private Task StartSessionAsync(User user) => HttpContext.SignInAsync(Session.For(user));
}

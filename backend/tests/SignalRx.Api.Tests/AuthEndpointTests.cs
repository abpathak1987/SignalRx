using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Tests;

// Needs SQL Server: set ConnectionStrings__SignalRx before running.
[Trait("Category", "Integration")]
public class AuthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string Password = "Correct-Horse-1";

    private readonly WebApplicationFactory<Program> _factory =
        factory.WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));

    private readonly string _slug = $"test-{Guid.NewGuid():N}";
    private readonly string _email = $"test-{Guid.NewGuid():N}@example.com";

    public async Task InitializeAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Sign_up_starts_a_session_and_logout_ends_it()
    {
        var client = _factory.CreateClient();

        var signUp = await SignUpAsync(client, _email);
        Assert.Equal(HttpStatusCode.Created, signUp.StatusCode);
        var cookie = Assert.Single(signUp.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal(_email, me.GetProperty("email").GetString());
        Assert.Equal("Test Client", me.GetProperty("workspaceName").GetString());
        Assert.Equal("member", me.GetProperty("role").GetString());
        Assert.False(me.TryGetProperty("passwordHash", out _));

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Login_ignores_the_case_of_the_email()
    {
        await SignUpAsync(_factory.CreateClient(), _email);

        var response = await LogInAsync(_email.ToUpperInvariant(), Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_gives_the_same_answer_for_a_wrong_password_and_an_unknown_email()
    {
        await SignUpAsync(_factory.CreateClient(), _email);

        var wrongPassword = await LogInAsync(_email, "wrong-password");
        var unknownEmail = await LogInAsync($"nobody-{_email}", Password);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await TitleAsync(wrongPassword), await TitleAsync(unknownEmail));
    }

    [Fact]
    public async Task An_email_can_only_sign_up_once()
    {
        await SignUpAsync(_factory.CreateClient(), _email);

        var second = await SignUpAsync(_factory.CreateClient(), _email.ToUpperInvariant(), $"{_slug}-2");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Sign_up_reports_errors_by_field()
    {
        var response = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/signup", new { token = "any", name = " ", password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(["name", "password"], errors.EnumerateObject().Select(error => error.Name).Order());
    }

    [Fact]
    public async Task Nobody_can_sign_up_without_a_valid_invitation()
    {
        var client = _factory.CreateClient();
        var token = await InviteAsync(_email);
        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(client, "made-up")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AcceptAsync(client, "")).StatusCode);

        var results = await Task.WhenAll(AcceptAsync(client, token), AcceptAsync(client, token));
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(client, token)).StatusCode);
    }

    [Fact]
    public async Task An_expired_invitation_is_refused()
    {
        var token = await InviteAsync(_email);
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().Invitations.Where(i => i.Email == _email)
            .ExecuteUpdateAsync(update => update.SetProperty(i => i.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));

        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(_factory.CreateClient(), token)).StatusCode);
    }

    [Fact]
    public async Task An_admin_invites_and_revokes_within_their_own_workspace()
    {
        var admin = await AdminAsync(_slug);
        var invited = await admin.PostAsJsonAsync("/api/people/invitations", new { email = _email, role = "admin" });
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        var invitation = await invited.Content.ReadFromJsonAsync<JsonElement>();
        var path = $"/api/people/invitations/{invitation.GetProperty("id").GetString()}";

        var people = await admin.GetFromJsonAsync<JsonElement>("/api/people");
        Assert.Equal(1, people.GetProperty("members").GetArrayLength());
        var listed = Assert.Single(people.GetProperty("invitations").EnumerateArray());
        Assert.Equal("admin", listed.GetProperty("role").GetString());
        Assert.False(listed.TryGetProperty("token", out _));
        Assert.False(listed.TryGetProperty("tokenHash", out _));

        var otherAdmin = await AdminAsync($"{_slug}-2");
        Assert.Equal(0, (await otherAdmin.GetFromJsonAsync<JsonElement>("/api/people")).GetProperty("invitations").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await otherAdmin.DeleteAsync(path)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(path)).StatusCode);
        var accepted = await AcceptAsync(_factory.CreateClient(), invitation.GetProperty("token").GetString()!);
        Assert.Equal(HttpStatusCode.NotFound, accepted.StatusCode);
    }

    [Fact]
    public async Task Inviting_again_replaces_the_first_link_and_members_cannot_be_invited()
    {
        var admin = await AdminAsync(_slug);
        var first = await InviteAsync(_email);
        var second = await InviteAsync(_email);

        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(_factory.CreateClient(), first)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await AcceptAsync(_factory.CreateClient(), second)).StatusCode);
        var again = await admin.PostAsJsonAsync("/api/people/invitations", new { email = _email });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Only_admins_can_see_and_invite_people()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/people")).StatusCode);

        var member = _factory.CreateClient();
        await SignUpAsync(member, _email);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/people")).StatusCode);
        var invite = await member.PostAsJsonAsync("/api/people/invitations", new { email = $"x-{_email}", role = "admin" });
        Assert.Equal(HttpStatusCode.Forbidden, invite.StatusCode);
    }

    [Fact]
    public async Task The_demo_login_is_hidden_outside_development()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _factory.CreateClient().GetAsync("/api/demo")).StatusCode);
    }

    private async Task<HttpResponseMessage> SignUpAsync(HttpClient client, string email, string? slug = null) =>
        await AcceptAsync(client, await InviteAsync(email, slug));

    private static Task<HttpResponseMessage> AcceptAsync(HttpClient client, string token) =>
        client.PostAsJsonAsync("/api/auth/signup", new { token, name = "Test Person", password = Password });

    private Task<string> InviteAsync(string email, string? slug = null, Role role = Role.Member) =>
        TestInvitations.CreateAsync(_factory.Services, slug ?? _slug, email, role);

    private async Task<HttpClient> AdminAsync(string slug)
    {
        var client = _factory.CreateClient();
        await AcceptAsync(client, await InviteAsync($"admin-{Guid.NewGuid():N}@example.com", slug, Role.Admin));
        return client;
    }

    private Task<HttpResponseMessage> LogInAsync(string email, string password) =>
        _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();
}

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Tests;

// Needs SQL Server: set ConnectionStrings__SignalRx before running.
// The exchange with an identity provider is covered by qa/tests/sso.spec.ts.
[Trait("Category", "Integration")]
public class SsoAccountTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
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
    public async Task Colleagues_share_their_clients_workspace()
    {
        var ana = await SignInAsync(_slug, "ana");
        var ben = await SignInAsync(_slug, "ben");

        Assert.NotEqual(ana.Id, ben.Id);
        Assert.Equal(ana.WorkspaceId, ben.WorkspaceId);
    }

    [Fact]
    public async Task The_same_person_keeps_their_account_when_their_details_change()
    {
        var before = await SignInAsync(_slug, "ana");
        var after = await SignInAsync(_slug, "ana", email: $"new-{_email}");

        Assert.Equal(before.Id, after.Id);
        Assert.Equal($"new-{_email}", after.Email);
    }

    [Fact]
    public async Task Subjects_that_differ_only_in_case_are_different_people()
    {
        Assert.NotEqual((await SignInAsync(_slug, "aBc")).Id, (await SignInAsync(_slug, "abc")).Id);
    }

    [Fact]
    public async Task The_same_identity_at_another_client_is_another_account()
    {
        var first = await SignInAsync(_slug, "ana");
        var second = await SignInAsync($"{_slug}-2", "ana");

        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.WorkspaceId, second.WorkspaceId);
    }

    [Fact]
    public async Task A_clients_identity_provider_cannot_take_over_a_password_account()
    {
        var token = await InviteAsync($"{_slug}-owner");
        var (owner, _) = await WithAccounts(accounts => accounts.SignUpAsync(token, "Owner", "Correct-Horse-1"));

        var intruder = await SignInAsync(_slug, "intruder");

        Assert.NotEqual(owner!.Id, intruder.Id);
        Assert.NotEqual(owner.WorkspaceId, intruder.WorkspaceId);
        var loggedIn = await WithAccounts(accounts => accounts.VerifyAsync(_email, "Correct-Horse-1"));
        Assert.Equal(owner.Id, loggedIn!.Id);
    }

    [Fact]
    public async Task Single_sign_on_users_cannot_log_in_with_a_password()
    {
        await SignInAsync(_slug, "ana");

        Assert.Null(await WithAccounts(accounts => accounts.VerifyAsync(_email, "")));
    }

    [Fact]
    public async Task A_new_person_needs_an_invitation()
    {
        Assert.Null(await TrySignInAsync(_slug, "ana", token: null));
        Assert.Null(await TrySignInAsync(_slug, "ana", token: "made-up"));

        var ana = await TrySignInAsync(_slug, "ana", await InviteAsync(_slug, Role.Admin));

        Assert.Equal(Role.Admin, ana!.Role);
        Assert.Equal(ana.Id, (await TrySignInAsync(_slug, "ana", token: null))!.Id);
    }

    [Fact]
    public async Task An_invitation_works_once()
    {
        var token = await InviteAsync(_slug);

        var results = await Task.WhenAll(TrySignInAsync(_slug, "ana", token), TrySignInAsync(_slug, "ben", token));

        Assert.Single(results, user => user is not null);
    }

    [Fact]
    public async Task An_invitation_to_one_client_does_not_open_another()
    {
        var token = await InviteAsync(_slug);

        Assert.Null(await TrySignInAsync($"{_slug}-2", "ana", token));
    }

    [Fact]
    public async Task First_logins_at_the_same_moment_create_one_workspace()
    {
        var users = await Task.WhenAll(SignInAsync(_slug, "ana"), SignInAsync(_slug, "ana"), SignInAsync(_slug, "ben"));

        Assert.Single(users.Select(user => user.WorkspaceId).Distinct());
        Assert.Equal(2, users.Select(user => user.Id).Distinct().Count());
    }

    // At a client that lets everyone join.
    private async Task<User> SignInAsync(string slug, string subject, string? email = null) =>
        (await WithAccounts(accounts => accounts.SignInWithSsoAsync(
            slug, "Test Client", Identity(subject, email ?? _email), token: null, anyoneCanJoin: true)))!;

    private Task<User?> TrySignInAsync(string slug, string subject, string? token) =>
        WithAccounts(accounts => accounts.SignInWithSsoAsync(
            slug, "Test Client", Identity(subject, _email), token, anyoneCanJoin: false));

    private static SsoIdentity Identity(string subject, string email) => new("https://idp.test", subject, "Test Person", email);

    private Task<string> InviteAsync(string slug, Role role = Role.Member) =>
        TestInvitations.CreateAsync(_factory.Services, slug, _email, role);

    private async Task<T> WithAccounts<T>(Func<AccountService, Task<T>> action)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AccountService>());
    }
}

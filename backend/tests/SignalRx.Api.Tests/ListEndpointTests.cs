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
public class ListEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory =
        factory.WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));

    private readonly string _slug = $"test-{Guid.NewGuid():N}";
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().Database.MigrateAsync();
        _admin = await SignUpAsync("Ana Admin", _slug, Role.Admin);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_new_workspace_has_no_lists()
    {
        Assert.Empty(await GetAllAsync(_admin));
    }

    [Fact]
    public async Task Creates_a_list()
    {
        var response = await CreateAsync(_admin, "  Channel ", "drillDown", " Where it runs ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var list = Assert.Single(await GetAllAsync(_admin));
        Assert.Equal("Channel", list.GetProperty("name").GetString());
        Assert.Equal("Where it runs", list.GetProperty("description").GetString());
        Assert.Equal("drillDown", list.GetProperty("type").GetString());
        Assert.Equal("Ana Admin", list.GetProperty("createdBy").GetString());
        Assert.EndsWith("Z", list.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task An_update_records_who_made_it_and_keeps_the_type()
    {
        var id = await CreateIdAsync(_admin, "Channel");
        var colleague = await SignUpAsync("Ben Colleague", _slug, Role.Admin);

        var response = await colleague.PutAsJsonAsync($"/api/lists/{id}", new { name = "Channels", type = "dependent" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Channels", list.GetProperty("name").GetString());
        Assert.Equal("dropdown", list.GetProperty("type").GetString());
        Assert.Equal("Ana Admin", list.GetProperty("createdBy").GetString());
        Assert.Equal("Ben Colleague", list.GetProperty("updatedBy").GetString());
    }

    [Fact]
    public async Task Names_are_unique_within_a_workspace_only()
    {
        await CreateAsync(_admin, "Channel");
        var id = await CreateIdAsync(_admin, "Brand");

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(_admin, "CHANNEL")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync($"/api/lists/{id}", new { name = "channel" })).StatusCode);
        var other = await SignUpAsync("Other", $"{_slug}-2", Role.Admin);
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(other, "Channel")).StatusCode);
    }

    [Fact]
    public async Task Reports_errors_by_field()
    {
        var response = await _admin.PostAsJsonAsync("/api/lists", new { name = " ", description = new string('x', 501) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(["description", "name", "type"], errors.EnumerateObject().Select(error => error.Name).Order());
    }

    [Fact]
    public async Task Deletes_the_chosen_lists()
    {
        var first = await CreateIdAsync(_admin, "One");
        var second = await CreateIdAsync(_admin, "Two");
        await CreateAsync(_admin, "Three");

        var response = await _admin.PostAsJsonAsync("/api/lists/delete", new { ids = new[] { first, second } });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Three", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Another_workspace_cannot_see_or_change_a_list()
    {
        var id = await CreateIdAsync(_admin, "Channel");
        var other = await SignUpAsync("Other", $"{_slug}-2", Role.Admin);

        Assert.Empty(await GetAllAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/lists/{id}", new { name = "Mine" })).StatusCode);
        await other.PostAsJsonAsync("/api/lists/delete", new { ids = new[] { id } });
        Assert.Single(await GetAllAsync(_admin));
    }

    [Fact]
    public async Task Only_admins_can_use_lists()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/lists")).StatusCode);
        var member = await SignUpAsync("Member", _slug, Role.Member);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/lists")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(member, "Channel")).StatusCode);
    }

    private async Task<HttpClient> SignUpAsync(string name, string slug, Role role)
    {
        var client = _factory.CreateClient();
        var token = await TestInvitations.CreateAsync(_factory.Services, slug, $"test-{Guid.NewGuid():N}@example.com", role);
        var response = await client.PostAsJsonAsync("/api/auth/signup", new { token, name, password = "Correct-Horse-1" });
        response.EnsureSuccessStatusCode();
        return client;
    }

    private static Task<HttpResponseMessage> CreateAsync(
        HttpClient client, string name, string type = "dropdown", string? description = null) =>
        client.PostAsJsonAsync("/api/lists", new { name, type, description });

    private static async Task<string> CreateIdAsync(HttpClient client, string name)
    {
        var response = await CreateAsync(client, name);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement[]> GetAllAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement[]>("/api/lists"))!;
}

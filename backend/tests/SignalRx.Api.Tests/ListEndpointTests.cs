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

    /// <summary>The address of the section under test. Every test also runs for powered lists.</summary>
    protected virtual string Path => "/api/lists";

    /// <summary>The address of the section whose lists must stay separate.</summary>
    protected virtual string OtherPath => "/api/powered-lists";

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
        var created = await CreateListAsync(_admin, "Channel");
        var colleague = await SignUpAsync("Ben Colleague", _slug, Role.Admin);

        var response = await UpdateAsync(colleague, created, "Channels", [["Email"], ["Web"]], "dependent");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Channels", list.GetProperty("name").GetString());
        Assert.Equal("dropdown", list.GetProperty("type").GetString());
        Assert.Equal("Ana Admin", list.GetProperty("createdBy").GetString());
        Assert.Equal("Ben Colleague", list.GetProperty("updatedBy").GetString());
        Assert.Equal([["Email"], ["Web"]], Rows(await GetAsync(_admin, created)));
    }

    [Fact]
    public async Task Keeps_the_values_without_spaces_around_them_and_empty_rows()
    {
        var response = await CreateAsync(_admin, "Region", "drillDown", columns: [" Region ", "Country"],
            rows: [["Europe", " Spain "], ["", " "], [], ["Europe"], ["Asia", null]]);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var list = await GetAsync(_admin, await response.Content.ReadFromJsonAsync<JsonElement>());
        Assert.Equal(["Region", "Country"], list.GetProperty("columns").Deserialize<string[]>()!);
        Assert.Equal([["Europe", "Spain"], ["Europe", ""], ["Asia", ""]], Rows(list));
    }

    [Fact]
    public async Task Reports_each_row_that_is_wrong()
    {
        var response = await CreateAsync(_admin, "Region", "dependent", columns: ["Region", "Country"],
            rows: [["Europe", "Spain"], [], ["EUROPE", "spain"], ["", "Japan"], [new string('x', 201)], ["a", "b", "c"]]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(["rows[2]", "rows[3]", "rows[4]", "rows[5]"], errors.EnumerateObject().Select(error => error.Name).Order());
        Assert.Equal("Row 3 is the same as row 1.", errors.GetProperty("rows[2]")[0].GetString());
        Assert.Empty(await GetAllAsync(_admin));
    }

    [Theory]
    [InlineData("dropdown")]
    [InlineData("dropdown", "One", "Two")]
    [InlineData("dependent", "One")]
    [InlineData("drillDown", "One", " ")]
    [InlineData("drillDown", "One", "ONE")]
    [InlineData("drillDown", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11")]
    public async Task Refuses_columns_that_do_not_fit_the_type(string type, params string[] columns)
    {
        var response = await CreateAsync(_admin, "Region", type, columns: columns);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal("columns", Assert.Single(errors.EnumerateObject()).Name);
    }

    [Fact]
    public async Task Allows_1000_rows_and_no_more()
    {
        string?[][] rows = [.. Enumerable.Range(1, 1001).Select(number => new[] { $"Value {number}" })];

        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(_admin, "Too long", rows: rows)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(_admin, "Long", rows: rows[..1000])).StatusCode);
    }

    [Fact]
    public async Task An_update_does_not_overwrite_a_change_it_has_not_seen()
    {
        var opened = await CreateListAsync(_admin, "Channel");
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(_admin, opened, "Channel", [["Email"]])).StatusCode);

        var response = await UpdateAsync(_admin, opened, "Channel", [["Web"]]);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal([["Email"]], Rows(await GetAsync(_admin, opened)));
    }

    [Fact]
    public async Task Names_are_unique_within_a_workspace_only()
    {
        await CreateAsync(_admin, "Channel");
        var brand = await CreateListAsync(_admin, "Brand");

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(_admin, "CHANNEL")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UpdateAsync(_admin, brand, "channel")).StatusCode);
        var other = await SignUpAsync("Other", $"{_slug}-2", Role.Admin);
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(other, "Channel")).StatusCode);
    }

    [Fact]
    public async Task Reports_errors_by_field()
    {
        var response = await _admin.PostAsJsonAsync(Path, new { name = " ", description = new string('x', 501) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(["description", "name", "type"], errors.EnumerateObject().Select(error => error.Name).Order());
    }

    [Fact]
    public async Task Deletes_the_chosen_lists()
    {
        var first = Id(await CreateListAsync(_admin, "One"));
        var second = Id(await CreateListAsync(_admin, "Two"));
        await CreateAsync(_admin, "Three");

        var response = await _admin.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { first, second } });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Three", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Another_workspace_cannot_see_or_change_a_list()
    {
        var list = await CreateListAsync(_admin, "Channel");
        var other = await SignUpAsync("Other", $"{_slug}-2", Role.Admin);

        Assert.Empty(await GetAllAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Path}/{Id(list)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(other, list, "Mine")).StatusCode);
        await other.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { Id(list) } });
        Assert.Single(await GetAllAsync(_admin));
    }

    [Fact]
    public async Task The_other_section_has_its_own_lists()
    {
        var list = await CreateListAsync(_admin, "Channel");
        var content = new { name = "Channel", type = "dropdown", columns = new[] { "Column 1" }, rows = Array.Empty<string[]>(), updatedAt = list.GetProperty("updatedAt") };

        Assert.Empty((await _admin.GetFromJsonAsync<JsonElement[]>(OtherPath))!);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync($"{OtherPath}/{Id(list)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.PutAsJsonAsync($"{OtherPath}/{Id(list)}", content)).StatusCode);
        await _admin.PostAsJsonAsync($"{OtherPath}/delete", new { ids = new[] { Id(list) } });
        Assert.Equal(HttpStatusCode.Created, (await _admin.PostAsJsonAsync(OtherPath, content)).StatusCode);
        Assert.Equal(Id(list), Id(Assert.Single(await GetAllAsync(_admin))));
    }

    [Fact]
    public async Task Only_admins_can_use_lists()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(Path)).StatusCode);
        var member = await SignUpAsync("Member", _slug, Role.Member);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(Path)).StatusCode);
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

    private Task<HttpResponseMessage> CreateAsync(
        HttpClient client, string name, string type = "dropdown", string? description = null,
        string[]? columns = null, string?[][]? rows = null) =>
        client.PostAsJsonAsync(Path, new
        {
            name,
            type,
            description,
            columns = columns ?? (type == "dropdown" ? ["Column 1"] : ["Column 1", "Column 2"]),
            rows = rows ?? [],
        });

    private async Task<JsonElement> CreateListAsync(HttpClient client, string name)
    {
        var response = await CreateAsync(client, name);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private Task<HttpResponseMessage> UpdateAsync(
        HttpClient client, JsonElement list, string name, string[][]? rows = null, string? type = null) =>
        client.PutAsJsonAsync($"{Path}/{Id(list)}", new
        {
            name,
            type,
            columns = list.GetProperty("columns"),
            rows = rows ?? [],
            updatedAt = list.GetProperty("updatedAt"),
        });

    private static string Id(JsonElement list) => list.GetProperty("id").GetString()!;

    private static string[][] Rows(JsonElement list) => list.GetProperty("rows").Deserialize<string[][]>()!;

    private Task<JsonElement> GetAsync(HttpClient client, JsonElement list) =>
        client.GetFromJsonAsync<JsonElement>($"{Path}/{Id(list)}");

    private async Task<JsonElement[]> GetAllAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement[]>(Path))!;
}

[Trait("Category", "Integration")]
public class PoweredListEndpointTests(WebApplicationFactory<Program> factory) : ListEndpointTests(factory)
{
    protected override string Path => "/api/powered-lists";

    protected override string OtherPath => "/api/lists";
}

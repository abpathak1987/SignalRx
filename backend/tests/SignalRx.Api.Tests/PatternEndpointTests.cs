using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Tests;

// Needs SQL Server: set ConnectionStrings__SignalRx before running.
[Trait("Category", "Integration")]
public class PatternEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string Path = "/api/patterns";
    private const string Constant = """{ "type": "constant", "value": "SRX" }""";

    private readonly WebApplicationFactory<Program> _factory =
        factory.WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));

    private readonly string _slug = $"test-{Guid.NewGuid():N}";
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().Database.MigrateAsync();
        _admin = await SignUpAsync(_slug, Role.Admin);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Keeps_every_kind_of_element_in_order()
    {
        var response = await _admin.PostAsJsonAsync(Path, new
        {
            name = "  Web code ",
            description = " For links ",
            delimiter = "_",
            isUnlocked = true,
            requiresUniqueness = true,
            elements = Elements("""
                { "value": " SRX ", "type": "constant" },
                { "type": "variable", "name": " Channel " },
                { "type": "autoNumber", "start": 0, "digits": 5 },
                { "type": "date", "format": "yyyyMMdd" },
                { "type": "random", "length": 8, "characters": "digits" }
                """),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var pattern = await _admin.GetFromJsonAsync<JsonElement>($"{Path}/{Id(created)}");
        Assert.Equal("Web code", pattern.GetProperty("name").GetString());
        Assert.Equal("For links", pattern.GetProperty("description").GetString());
        Assert.Equal("_", pattern.GetProperty("delimiter").GetString());
        Assert.True(pattern.GetProperty("isUnlocked").GetBoolean());
        Assert.True(pattern.GetProperty("requiresUniqueness").GetBoolean());
        Assert.EndsWith("Z", pattern.GetProperty("updatedAt").GetString());
        var expected = Elements("""
            { "type": "constant", "value": "SRX" },
            { "type": "variable", "name": "Channel" },
            { "type": "autoNumber", "start": 0, "digits": 5 },
            { "type": "date", "format": "yyyyMMdd" },
            { "type": "random", "length": 8, "characters": "digits" }
            """);
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(pattern.GetProperty("elements").GetRawText())));
    }

    [Theory]
    [InlineData("""{ "type": "constant", "value": " " }""")]
    [InlineData("""{ "type": "variable" }""")]
    [InlineData("""{ "type": "autoNumber", "start": -1, "digits": 5 }""")]
    [InlineData("""{ "type": "autoNumber", "start": 1, "digits": 11 }""")]
    [InlineData("""{ "type": "autoNumber", "start": null, "digits": null }""")]
    [InlineData("""{ "type": "date", "format": "fffffff" }""")]
    [InlineData("""{ "type": "random", "length": 33, "characters": "letters" }""")]
    [InlineData("""{ "value": "no type" }""")]
    [InlineData("null")]
    public async Task Reports_which_element_is_wrong(string element)
    {
        var errors = await GetErrorsAsync(await CreateAsync(_admin, "Code", $"{Constant}, {element}"));

        Assert.Equal("elements[1]", Assert.Single(errors));
        Assert.Empty(await GetAllAsync(_admin));
    }

    [Fact]
    public async Task Reports_errors_by_field()
    {
        var empty = await _admin.PostAsJsonAsync(Path, new { name = "Code", delimiter = "#", elements = Array.Empty<object>() });
        var tooMany = await CreateAsync(_admin, "Code", string.Join(',', Enumerable.Repeat(Constant, 21)));

        Assert.Equal(["delimiter", "elements"], await GetErrorsAsync(empty));
        Assert.Equal(["elements"], await GetErrorsAsync(tooMany));
        Assert.Equal(["name"], await GetErrorsAsync(await CreateAsync(_admin, " ")));
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(_admin, "Code", """{ "type": "unknown" }""")).StatusCode);
    }

    [Fact]
    public async Task An_update_does_not_overwrite_a_change_it_has_not_seen()
    {
        var opened = await CreatePatternAsync(_admin, "Code");

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(_admin, opened, "First")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UpdateAsync(_admin, opened, "Second")).StatusCode);
        Assert.Equal("First", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Names_are_unique_within_a_workspace_only()
    {
        await CreatePatternAsync(_admin, "Code");
        var second = await CreatePatternAsync(_admin, "Second");
        var other = await SignUpAsync($"{_slug}-2", Role.Admin);

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(_admin, "CODE")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UpdateAsync(_admin, second, "code")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(other, "Code")).StatusCode);
    }

    [Fact]
    public async Task Deletes_the_chosen_patterns()
    {
        var first = await CreatePatternAsync(_admin, "One");
        var second = await CreatePatternAsync(_admin, "Two");
        await CreatePatternAsync(_admin, "Three");

        var response = await _admin.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { Id(first), Id(second) } });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Three", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Another_workspace_cannot_see_or_change_a_pattern()
    {
        var pattern = await CreatePatternAsync(_admin, "Code");
        var other = await SignUpAsync($"{_slug}-2", Role.Admin);

        Assert.Empty(await GetAllAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Path}/{Id(pattern)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(other, pattern, "Mine")).StatusCode);
        await other.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { Id(pattern) } });
        Assert.Equal("Code", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Only_admins_can_use_patterns()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(Path)).StatusCode);
        var member = await SignUpAsync(_slug, Role.Member);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(member, "Code")).StatusCode);
    }

    private async Task<HttpClient> SignUpAsync(string slug, Role role)
    {
        var client = _factory.CreateClient();
        var token = await TestInvitations.CreateAsync(_factory.Services, slug, $"test-{Guid.NewGuid():N}@example.com", role);
        var response = await client.PostAsJsonAsync("/api/auth/signup", new { token, name = "Test", password = "Correct-Horse-1" });
        response.EnsureSuccessStatusCode();
        return client;
    }

    private static JsonNode Elements(string json) => JsonNode.Parse($"[{json}]")!;

    private static string Id(JsonElement pattern) => pattern.GetProperty("id").GetString()!;

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, string name, string elements = Constant) =>
        client.PostAsJsonAsync(Path, new { name, elements = Elements(elements) });

    private static async Task<JsonElement> CreatePatternAsync(HttpClient client, string name)
    {
        var response = await CreateAsync(client, name);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> UpdateAsync(HttpClient client, JsonElement pattern, string name) =>
        client.PutAsJsonAsync($"{Path}/{Id(pattern)}", new
        {
            name,
            elements = pattern.GetProperty("elements"),
            updatedAt = pattern.GetProperty("updatedAt"),
        });

    private static async Task<JsonElement[]> GetAllAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement[]>(Path))!;

    private static async Task<string[]> GetErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        return [.. errors.EnumerateObject().Select(error => error.Name).Order()];
    }
}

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
public class FieldSetEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string Path = "/api/field-sets";
    private const string Text = """{ "type": "text", "name": "Campaign" }""";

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
    public async Task Keeps_every_type_of_field_in_order()
    {
        var country = await CreateListAsync(_admin, "lists", "Country", ["Country"], [["India"]]);
        var region = await CreateListAsync(_admin, "powered-lists", "Region", ["Region", "Country"], [["Asia", "India"]]);
        var pattern = await CreatePatternAsync(_admin, "Web code");

        var response = await CreateAsync(_admin, " Paid search ", $$"""
            { "type": "text", "name": " Campaign ", "description": " The name ", "isRequired": true },
            { "type": "number", "name": "Budget" },
            { "type": "date", "name": "Start", "format": "yyyy-MM-dd" },
            { "type": "list", "name": "Country", "listId": "{{country}}", "column": "ignored" },
            { "type": "list", "name": "Region", "listId": "{{region}}", "column": "Region" },
            { "type": "constant", "name": "Source", "value": " Search " },
            { "type": "autoNumber", "name": "Number", "start": 1, "digits": 4 },
            { "type": "autofill", "name": "Code", "patternId": "{{pattern}}" },
            { "type": "concatenation", "name": "Label", "fields": [" campaign ", "Country"], "delimiter": "_" }
            """, description: " For search ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var set = await _admin.GetFromJsonAsync<JsonElement>($"{Path}/{Id(await response.Content.ReadFromJsonAsync<JsonElement>())}");
        Assert.Equal("Paid search", set.GetProperty("name").GetString());
        Assert.Equal("For search", set.GetProperty("description").GetString());
        var expected = Fields($$"""
            { "type": "text", "name": "Campaign", "description": "The name", "isRequired": true },
            { "type": "number", "name": "Budget", "description": null, "isRequired": false },
            { "type": "date", "format": "yyyy-MM-dd", "name": "Start", "description": null, "isRequired": false },
            { "type": "list", "listId": "{{country}}", "column": null, "name": "Country", "description": null, "isRequired": false },
            { "type": "list", "listId": "{{region}}", "column": "Region", "name": "Region", "description": null, "isRequired": false },
            { "type": "constant", "value": "Search", "name": "Source", "description": null, "isRequired": false },
            { "type": "autoNumber", "start": 1, "digits": 4, "name": "Number", "description": null, "isRequired": false },
            { "type": "autofill", "patternId": "{{pattern}}", "name": "Code", "description": null, "isRequired": false },
            { "type": "concatenation", "fields": ["campaign", "Country"], "delimiter": "_", "name": "Label", "description": null, "isRequired": false }
            """);
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(set.GetProperty("fields").GetRawText())), set.GetProperty("fields").GetRawText());

        var listed = Assert.Single(await GetAllAsync(_admin));
        Assert.Equal(9, listed.GetProperty("fieldCount").GetInt32());
        Assert.Equal(["Country", "Region"], listed.GetProperty("lists").EnumerateArray().Select(list => list.GetProperty("name").GetString()));
        Assert.Equal("powered", listed.GetProperty("lists")[1].GetProperty("kind").GetString());
    }

    [Theory]
    [InlineData("""{ "type": "text", "name": " " }""")]
    [InlineData("""{ "type": "text", "name": "CAMPAIGN" }""")]
    [InlineData("""{ "type": "date", "name": "Start", "format": "dd" }""")]
    [InlineData("""{ "type": "list", "name": "Country" }""")]
    [InlineData("""{ "type": "list", "name": "Country", "listId": "01a25000-0000-7000-8000-000000000000" }""")]
    [InlineData("""{ "type": "constant", "name": "Source", "value": "" }""")]
    [InlineData("""{ "type": "autoNumber", "name": "Number", "start": 1, "digits": 0 }""")]
    [InlineData("""{ "type": "autofill", "name": "Code", "patternId": "01a25000-0000-7000-8000-000000000000" }""")]
    [InlineData("""{ "type": "concatenation", "name": "Label", "fields": ["Campaign"], "delimiter": "_" }""")]
    [InlineData("""{ "type": "concatenation", "name": "Label", "fields": ["Campaign", "Nothing"], "delimiter": "_" }""")]
    [InlineData("""{ "type": "concatenation", "name": "Label", "fields": ["Campaign", "label"], "delimiter": "_" }""")]
    [InlineData("""{ "name": "No type" }""")]
    [InlineData("null")]
    public async Task Reports_which_field_is_wrong(string field)
    {
        var errors = await GetErrorsAsync(await CreateAsync(_admin, "Set", $"{Text}, {field}"));

        Assert.Equal("fields[1]", Assert.Single(errors));
        Assert.Empty(await GetAllAsync(_admin));
    }

    [Fact]
    public async Task Finds_fields_that_are_joined_from_each_other()
    {
        var errors = await GetErrorsAsync(await CreateAsync(_admin, "Set", $$"""
            {{Text}},
            { "type": "concatenation", "name": "A", "fields": ["Campaign", "B"], "delimiter": "" },
            { "type": "concatenation", "name": "B", "fields": ["Campaign", "A"], "delimiter": "" }
            """));

        Assert.Equal(["fields[1]", "fields[2]"], errors);
    }

    [Fact]
    public async Task Needs_a_column_of_a_list_with_several()
    {
        var region = await CreateListAsync(_admin, "lists", "Region", ["Region", "Country"], [["Asia", "India"]]);

        var errors = await GetErrorsAsync(await CreateAsync(_admin, "Set", $$"""{ "type": "list", "name": "Region", "listId": "{{region}}", "column": "City" }"""));

        Assert.Equal(["fields[0]"], errors);
    }

    [Fact]
    public async Task Cannot_use_a_list_or_pattern_of_another_workspace()
    {
        var other = await SignUpAsync($"{_slug}-2", Role.Admin);
        var list = await CreateListAsync(other, "lists", "Country", ["Country"], [["India"]]);
        var pattern = await CreatePatternAsync(other, "Code");

        var errors = await GetErrorsAsync(await CreateAsync(_admin, "Set", $$"""
            { "type": "list", "name": "Country", "listId": "{{list}}" },
            { "type": "autofill", "name": "Code", "patternId": "{{pattern}}" }
            """));
        var options = await _admin.GetFromJsonAsync<JsonElement>($"{Path}/options");

        Assert.Equal(["fields[0]", "fields[1]"], errors);
        Assert.Empty(options.GetProperty("lists").EnumerateArray());
        Assert.Empty(options.GetProperty("patterns").EnumerateArray());
    }

    [Fact]
    public async Task Offers_the_lists_with_their_columns_and_the_patterns()
    {
        var list = await CreateListAsync(_admin, "powered-lists", "Region", ["Region", "Country"], [["Asia", "India"]]);
        await CreatePatternAsync(_admin, "Code");

        var options = await _admin.GetFromJsonAsync<JsonElement>($"{Path}/options");

        var option = Assert.Single(options.GetProperty("lists").EnumerateArray());
        Assert.Equal((list, "powered", "Region"), (option.GetProperty("id").GetString(), option.GetProperty("kind").GetString(), option.GetProperty("name").GetString()));
        Assert.Equal(["Region", "Country"], option.GetProperty("columns").EnumerateArray().Select(column => column.GetString()));
        Assert.Equal("Code", Assert.Single(options.GetProperty("patterns").EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_list_or_pattern_in_use_cannot_be_deleted_and_lists_show_where_they_are_used()
    {
        var list = await CreateListAsync(_admin, "lists", "Country", ["Country"], [["India"]]);
        var pattern = await CreatePatternAsync(_admin, "Code");
        var set = await CreateSetAsync(_admin, "Paid search", $$"""
            { "type": "list", "name": "Country", "listId": "{{list}}" },
            { "type": "autofill", "name": "Code", "patternId": "{{pattern}}" }
            """);

        var listed = Assert.Single((await _admin.GetFromJsonAsync<JsonElement[]>("/api/lists"))!);
        Assert.Equal(["Paid search"], listed.GetProperty("fieldSets").EnumerateArray().Select(name => name.GetString()));
        var deleteList = await _admin.PostAsJsonAsync("/api/lists/delete", new { ids = new[] { list } });
        Assert.Equal(HttpStatusCode.Conflict, deleteList.StatusCode);
        Assert.Contains("Paid search", (await deleteList.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync("/api/patterns/delete", new { ids = new[] { pattern } })).StatusCode);

        await _admin.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { Id(set) } });
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsJsonAsync("/api/lists/delete", new { ids = new[] { list } })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsJsonAsync("/api/patterns/delete", new { ids = new[] { pattern } })).StatusCode);
    }

    [Fact]
    public async Task An_update_does_not_overwrite_a_change_it_has_not_seen()
    {
        var opened = await CreateSetAsync(_admin, "Set");

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(_admin, opened, "First")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UpdateAsync(_admin, opened, "Second")).StatusCode);
        Assert.Equal("First", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Names_are_unique_within_a_workspace_only()
    {
        await CreateSetAsync(_admin, "Set");
        var other = await SignUpAsync($"{_slug}-2", Role.Admin);

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(_admin, "SET")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(other, "Set")).StatusCode);
        Assert.Equal(["name"], await GetErrorsAsync(await CreateAsync(_admin, " ")));
    }

    [Fact]
    public async Task An_empty_field_set_can_be_saved_and_deleted()
    {
        var set = await CreateSetAsync(_admin, "Empty", "");

        Assert.Empty(set.GetProperty("fields").EnumerateArray());
        await _admin.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { Id(set) } });
        Assert.Empty(await GetAllAsync(_admin));
    }

    [Fact]
    public async Task Another_workspace_cannot_see_or_change_a_field_set()
    {
        var set = await CreateSetAsync(_admin, "Set");
        var other = await SignUpAsync($"{_slug}-2", Role.Admin);

        Assert.Empty(await GetAllAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Path}/{Id(set)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(other, set, "Mine")).StatusCode);
        await other.PostAsJsonAsync($"{Path}/delete", new { ids = new[] { Id(set) } });
        Assert.Equal("Set", Assert.Single(await GetAllAsync(_admin)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Only_admins_can_use_field_sets()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(Path)).StatusCode);
        var member = await SignUpAsync(_slug, Role.Member);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync($"{Path}/options")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(member, "Set")).StatusCode);
    }

    private async Task<HttpClient> SignUpAsync(string slug, Role role)
    {
        var client = _factory.CreateClient();
        var token = await TestInvitations.CreateAsync(_factory.Services, slug, $"test-{Guid.NewGuid():N}@example.com", role);
        var response = await client.PostAsJsonAsync("/api/auth/signup", new { token, name = "Test", password = "Correct-Horse-1" });
        response.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<string> CreateListAsync(HttpClient client, string section, string name, string[] columns, string[][] rows)
    {
        var response = await client.PostAsJsonAsync($"/api/{section}", new
        {
            name,
            type = columns.Length == 1 ? "dropdown" : "drillDown",
            columns,
            rows,
        });
        response.EnsureSuccessStatusCode();
        return Id(await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static async Task<string> CreatePatternAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/patterns", new { name, elements = new[] { new { type = "constant", value = "WEB" } } });
        response.EnsureSuccessStatusCode();
        return Id(await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static JsonNode Fields(string json) => JsonNode.Parse($"[{json}]")!;

    private static string Id(JsonElement item) => item.GetProperty("id").GetString()!;

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, string name, string fields = Text, string? description = null) =>
        client.PostAsJsonAsync(Path, new { name, description, fields = Fields(fields) });

    private static async Task<JsonElement> CreateSetAsync(HttpClient client, string name, string fields = Text)
    {
        var response = await CreateAsync(client, name, fields);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> UpdateAsync(HttpClient client, JsonElement set, string name) =>
        client.PutAsJsonAsync($"{Path}/{Id(set)}", new
        {
            name,
            fields = set.GetProperty("fields"),
            updatedAt = set.GetProperty("updatedAt"),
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

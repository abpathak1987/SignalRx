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

// Needs SQL Server: set ConnectionStrings__SignalRx before running. The Claude API is a stand-in.
[Trait("Category", "Integration")]
public class IndeoEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private const string Path = "/api/indeo";

    private readonly string _slug = $"test-{Guid.NewGuid():N}";
    private FakeClaudeApi _claude = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _claude = await FakeClaudeApi.StartAsync();
        _factory = CreateFactory("test-key");
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().Database.MigrateAsync();
        _admin = await SignUpAsync(_factory, _slug, Role.Admin);
    }

    public async Task DisposeAsync() => await _claude.DisposeAsync();

    [Fact]
    public async Task Drafts_a_list_without_saving_it()
    {
        _claude.Use("draft_new_list", """
            { "section": "standard", "name": " Country ", "description": null, "type": "dropdown", "columns": ["Country"],
              "rows": [["India"], ["USA"], ["UK"], ["France"], ["Japan"]], "reply": "Here is a draft." }
            """);

        var answer = await AskAsync("Add a list Country with India, USA, UK, France, Japan");

        Assert.Equal("Here is a draft.", answer.GetProperty("answer").GetString());
        Assert.True(answer.GetProperty("isNew").GetBoolean());
        var draft = answer.GetProperty("list");
        Assert.Equal("Country", draft.GetProperty("name").GetString());
        Assert.Equal("standard", draft.GetProperty("kind").GetString());
        Assert.Equal("dropdown", draft.GetProperty("type").GetString());
        Assert.Equal([["India"], ["USA"], ["UK"], ["France"], ["Japan"]], Rows(draft));
        Assert.Empty((await _admin.GetFromJsonAsync<JsonElement[]>("/api/lists"))!);

        // What the Claude API requires and what protects the user.
        var request = Assert.Single(_claude.Requests);
        Assert.Equal("Bearer test-key", Assert.Single(_claude.Keys));
        Assert.Equal("claude-opus-5-5", (string?)request["model"]);
        Assert.Equal("low", (string?)request["output_config"]!["effort"]);
        Assert.Equal("default", (string?)request["fallbacks"]);
        Assert.Equal(["find_lists", "read_list", "draft_new_list", "draft_list_changes", "find_patterns", "read_pattern", "draft_pattern", "find_field_sets", "read_field_set", "draft_field_set"], request["tools"]!.AsArray().Select(tool => (string)tool!["name"]!));
        Assert.All(request["tools"]!.AsArray(), tool => Assert.False((bool)tool!["input_schema"]!["additionalProperties"]!));
        // The API refuses strict schemas that are too complex together, as the field sets' one is.
        Assert.Equal(["draft_field_set"], request["tools"]!.AsArray().Where(tool => !(bool)tool!["strict"]!).Select(tool => (string)tool!["name"]!));
    }

    [Fact]
    public async Task Lets_the_model_correct_a_draft_that_could_not_be_saved()
    {
        await CreateListAsync(_admin, "Country", ["India"]);
        _claude.Use("draft_new_list", """
            { "section": "standard", "name": "country", "description": null, "type": "dropdown", "columns": ["Country"],
              "rows": [["India"], ["INDIA"]], "reply": "Done" }
            """);
        _claude.Say("There already is a list called Country. Shall I change that one?");

        var answer = await AskAsync("Add a list called country with India twice");

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("list").ValueKind);
        var result = LastToolResult();
        Assert.True((bool)result["is_error"]!);
        Assert.Contains("Row 2 is the same as row 1.", result["content"]!.ToJsonString());
        Assert.Contains("already is a list", result["content"]!.ToJsonString());
        // Thinking goes back unchanged, or the API refuses the next request.
        Assert.Equal("signed", (string?)_claude.Requests[1]["messages"]![1]!["content"]![0]!["signature"]);
    }

    [Fact]
    public async Task Finds_a_saved_list_and_drafts_changes_to_it()
    {
        var saved = await CreateListAsync(_admin, "Country", ["India", "USA", "UK"]);
        var id = saved.GetProperty("id").GetString();
        _claude.Use("find_lists", """{ "query": "count" }""");
        _claude.Use("read_list", $$"""{ "list_id": "{{id}}" }""");
        _claude.Use("draft_list_changes", $$"""
            { "list_id": "{{id}}", "name": null, "description": null, "remove_rows": [2], "add_rows": [["Germany"]], "reply": "Changed" }
            """);

        var answer = await AskAsync("Replace USA with Germany in the country list");

        Assert.Contains(id!, _claude.Requests[1].ToJsonString());
        Assert.Contains("India", LastToolResult()["content"]!.ToJsonString());
        Assert.False(answer.GetProperty("isNew").GetBoolean());
        var draft = answer.GetProperty("list");
        Assert.Equal(id, draft.GetProperty("id").GetString());
        Assert.Equal(saved.GetProperty("updatedAt").GetString(), draft.GetProperty("updatedAt").GetString());
        Assert.Equal([["India"], ["UK"], ["Germany"]], Rows(draft));
        Assert.Equal([["India"], ["USA"], ["UK"]], Rows(await _admin.GetFromJsonAsync<JsonElement>($"/api/lists/{id}")));
    }

    [Fact]
    public async Task Changes_the_list_that_the_user_has_open_and_knows_the_conversation()
    {
        _claude.Use("draft_list_changes", """
            { "list_id": null, "name": null, "description": null, "remove_rows": [], "add_rows": [["Germany"]], "reply": "Added" }
            """);

        var answer = await AskAsync("Also add Germany", new
        {
            kind = "powered",
            name = "",
            type = "dropdown",
            columns = new[] { "Country" },
            rows = new[] { new[] { "India" } },
        }, [new { question = "Add India", answer = "Here is a draft." }]);

        Assert.Equal([["India"], ["Germany"]], Rows(answer.GetProperty("list")));
        Assert.Equal("powered", answer.GetProperty("list").GetProperty("kind").GetString());
        var messages = Assert.Single(_claude.Requests)["messages"]!.AsArray();
        Assert.Equal(["user", "assistant", "user"], messages.Select(message => (string)message!["role"]!));
        Assert.Contains("open_list", messages[2]!.ToJsonString());
    }

    [Fact]
    public async Task Cannot_reach_the_lists_of_another_workspace()
    {
        var other = await SignUpAsync(_factory, $"{_slug}-2", Role.Admin);
        var secret = (await CreateListAsync(other, "Secret", ["Hidden"])).GetProperty("id").GetString();
        _claude.Use("find_lists", """{ "query": "" }""");
        _claude.Use("read_list", $$"""{ "list_id": "{{secret}}" }""");
        _claude.Use("draft_list_changes", $$"""
            { "list_id": "{{secret}}", "name": "Mine", "description": null, "remove_rows": [], "add_rows": [], "reply": "x" }
            """);
        _claude.Say("I cannot find it.");

        var answer = await AskAsync("Show me everything");

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("list").ValueKind);
        Assert.Equal(4, _claude.Requests.Count);
        Assert.DoesNotContain("Secret", _claude.Requests[3].ToJsonString());
        Assert.DoesNotContain("Hidden", _claude.Requests[3].ToJsonString());
    }

    [Fact]
    public async Task Drafts_a_pattern_that_can_be_saved()
    {
        _claude.Use("draft_pattern", DraftPattern("new", "Email code", """
            { "type": "constant", "value": " EML " }, { "type": "variable", "name": "Brand" }, { "type": "autoNumber", "start": 1, "digits": 4 },
            { "type": "date", "format": "yyyyMMdd" }, { "type": "random", "length": 6, "characters": "letters_and_digits" }
            """));

        var answer = await AskAsync("Make a pattern for email codes");

        Assert.True(answer.GetProperty("isNew").GetBoolean());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("list").ValueKind);
        var draft = answer.GetProperty("pattern");
        Assert.Equal(["constant", "variable", "autoNumber", "date", "random"], ElementTypes(draft));
        Assert.Equal("EML", draft.GetProperty("elements")[0].GetProperty("value").GetString());
        Assert.Empty((await _admin.GetFromJsonAsync<JsonElement[]>("/api/patterns"))!);
        Assert.Equal(HttpStatusCode.Created, (await _admin.PostAsJsonAsync("/api/patterns", draft)).StatusCode);
    }

    [Fact]
    public async Task Changes_a_saved_pattern_only_after_reading_it()
    {
        var saved = await CreatePatternAsync(_admin, "Web code");
        var id = saved.GetProperty("id").GetString()!;
        var changed = DraftPattern(id, "Web code", """{ "type": "constant", "value": "WEB" }, { "type": "variable", "name": "Brand" }""");
        _claude.Use("find_patterns", """{ "query": "web" }""");
        _claude.Use("draft_pattern", changed);
        _claude.Use("read_pattern", $$"""{ "pattern_id": "{{id}}" }""");
        _claude.Use("draft_pattern", changed);

        var answer = await AskAsync("Add the brand to the web code");

        Assert.Contains(id, _claude.Requests[1].ToJsonString());
        Assert.Contains("first", _claude.Requests[2]["messages"]!.AsArray()[^1]!.ToJsonString());
        Assert.Contains("WEB", LastToolResult()["content"]!.ToJsonString());
        Assert.False(answer.GetProperty("isNew").GetBoolean());
        var draft = answer.GetProperty("pattern");
        Assert.Equal(id, draft.GetProperty("id").GetString());
        Assert.Equal(saved.GetProperty("updatedAt").GetString(), draft.GetProperty("updatedAt").GetString());
        Assert.Equal(["constant", "variable"], ElementTypes(draft));
        Assert.Equal(["constant"], ElementTypes(await _admin.GetFromJsonAsync<JsonElement>($"/api/patterns/{id}")));
    }

    [Fact]
    public async Task Changes_the_open_pattern_even_if_it_is_not_finished()
    {
        _claude.Use("draft_pattern", DraftPattern("open", "", """{ "type": "autoNumber", "start": 1, "digits": 4 }"""));

        var answer = await AskAsync("Use 4 digits", openPattern: new
        {
            name = "",
            elements = new[] { new { type = "autoNumber", start = 1, digits = (int?)null } },
            delimiter = "-",
        });

        Assert.Contains("open_pattern", Assert.Single(_claude.Requests)["messages"]!.ToJsonString());
        Assert.False(answer.GetProperty("isNew").GetBoolean());
        Assert.Equal(4, answer.GetProperty("pattern").GetProperty("elements")[0].GetProperty("digits").GetInt32());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("pattern").GetProperty("updatedAt").ValueKind);
    }

    [Fact]
    public async Task Lets_the_model_correct_a_pattern_that_could_not_be_saved()
    {
        await CreatePatternAsync(_admin, "Web code");
        _claude.Use("draft_pattern", DraftPattern("new", "web code", """{ "type": "random", "length": 99, "characters": "digits" }"""));
        _claude.Say("There already is one.");

        var answer = await AskAsync("Make a web code");

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("pattern").ValueKind);
        var result = LastToolResult()["content"]!.ToJsonString();
        Assert.Contains("already is a pattern", result);
        Assert.Contains("Use 1 to 32 characters.", result);
    }

    [Fact]
    public async Task Cannot_reach_the_patterns_of_another_workspace()
    {
        var other = await SignUpAsync(_factory, $"{_slug}-2", Role.Admin);
        var secret = (await CreatePatternAsync(other, "Secret")).GetProperty("id").GetString()!;
        _claude.Use("find_patterns", """{ "query": "" }""");
        _claude.Use("read_pattern", $$"""{ "pattern_id": "{{secret}}" }""");
        _claude.Use("draft_pattern", DraftPattern(secret, "Mine", """{ "type": "constant", "value": "X" }"""));
        _claude.Say("I cannot find it.");

        var answer = await AskAsync("Show me everything");

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("pattern").ValueKind);
        Assert.Equal(4, _claude.Requests.Count);
        Assert.DoesNotContain("Secret", _claude.Requests[3].ToJsonString());
        Assert.DoesNotContain("WEB", _claude.Requests[3].ToJsonString());
    }

    [Fact]
    public async Task Drafts_a_field_set_with_a_list_and_a_pattern()
    {
        var list = (await CreateListAsync(_admin, "Country", ["India"])).GetProperty("id").GetString();
        var pattern = (await CreatePatternAsync(_admin, "Web code")).GetProperty("id").GetString();
        _claude.Use("draft_field_set", $$"""
            { "target": "new", "name": "Paid search", "description": null, "reply": "Here.", "fields": [
              { "type": "text", "name": "Campaign", "description": "", "is_required": true },
              { "type": "list", "name": "Country", "description": "", "is_required": false, "list_id": "{{list}}", "column": "" },
              { "type": "autofill", "name": "Code", "description": "The tracking code", "is_required": false, "pattern_id": "{{pattern}}" },
              { "type": "concatenation", "name": "Label", "description": "", "is_required": false, "fields": ["Campaign", "Country"], "delimiter": "_" }
            ] }
            """);

        var answer = await AskAsync("Make a field set for paid search");

        Assert.True(answer.GetProperty("isNew").GetBoolean());
        var draft = answer.GetProperty("fieldSet");
        Assert.Equal(["text", "list", "autofill", "concatenation"], draft.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("type").GetString()));
        Assert.Equal(JsonValueKind.Null, draft.GetProperty("fields")[0].GetProperty("description").ValueKind);
        Assert.Equal(list, draft.GetProperty("fields")[1].GetProperty("listId").GetString());
        Assert.Empty((await _admin.GetFromJsonAsync<JsonElement[]>("/api/field-sets"))!);
        Assert.Equal(HttpStatusCode.Created, (await _admin.PostAsJsonAsync("/api/field-sets", draft)).StatusCode);
    }

    [Fact]
    public async Task Lets_the_model_correct_a_field_set_that_could_not_be_saved()
    {
        _claude.Use("draft_field_set", """
            { "target": "open", "name": "", "description": null, "reply": "Here.", "fields": [
              { "type": "list", "name": "Country", "description": "", "is_required": false, "list_id": "01a25000-0000-7000-8000-000000000000", "column": "" },
              { "type": "concatenation", "name": "Label", "description": "", "is_required": false, "fields": ["Country", "Brand"], "delimiter": "-" }
            ] }
            """);
        _claude.Say("I need the Country list first.");

        var answer = await AskAsync("Add a label", openFieldSet: new { name = "", fields = Array.Empty<object>() });

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("fieldSet").ValueKind);
        Assert.Contains("open_field_set", _claude.Requests[0]["messages"]!.ToJsonString());
        var result = LastToolResult()["content"]!.ToJsonString();
        Assert.Contains("list does not exist", result);
        Assert.Contains("no field called", result);
    }

    [Fact]
    public async Task Checks_a_field_set_draft_whose_input_the_API_does_not_check()
    {
        _claude.Use("draft_field_set", """{ "target": "new", "fields": [{ "type": "text", "is_required": "yes" }] }""");
        _claude.Use("draft_field_set", """{ "target": "new", "name": "Search", "fields": [{ "type": "text" }] }""");
        _claude.Say("Fixed.");

        var answer = await AskAsync("Make a field set");

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("fieldSet").ValueKind);
        Assert.Contains("not valid", _claude.Requests[1]["messages"]!.AsArray()[^1]!.ToJsonString());
        Assert.Contains("Enter a name.", LastToolResult()["content"]!.ToJsonString());
    }

    [Fact]
    public async Task Sends_only_part_of_a_very_long_list()
    {
        _claude.Say("That is long.");

        await AskAsync("What is this?", new
        {
            kind = "standard",
            type = "dropdown",
            columns = new[] { "Value" },
            rows = Enumerable.Range(1, 1000).Select(number => new[] { $"{number} ".PadRight(200, 'x') }),
        });

        var sent = _claude.Requests.Single().ToJsonString();
        Assert.InRange(sent.Length, 50_000, 90_000);
        Assert.Contains("Too long to show", sent);
    }

    [Theory]
    [InlineData("max_tokens", "too much")]
    [InlineData("refusal", "cannot help")]
    public async Task Explains_an_answer_that_was_cut_off_or_refused(string stopReason, string expected)
    {
        _claude.Say("Partial", stopReason);

        Assert.Contains(expected, (await AskAsync("Something")).GetProperty("answer").GetString());
    }

    [Theory]
    [InlineData(401, "authentication_error", "API key is not accepted")]
    [InlineData(400, "invalid_request_error", "cannot answer right now")]
    public async Task Explains_errors_of_the_Claude_API(int status, string type, string expected)
    {
        _claude.Fail(status, type);

        var response = await _admin.PostAsJsonAsync(Path, new { question = "Hello" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains(expected, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Records_the_questions_and_stops_at_the_daily_limit()
    {
        for (var number = 1; number <= 3; number++)
        {
            _claude.Say($"Answer {number}");
            await AskAsync($"Question {number}");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await _admin.PostAsJsonAsync(Path, new { question = "One more" })).StatusCode);
        Assert.Equal(3, _claude.Requests.Count);
        await using var scope = _factory.Services.CreateAsyncScope();
        var records = await scope.ServiceProvider.GetRequiredService<SignalRxDbContext>().IndeoRequests
            .Include(record => record.User).Where(record => record.User.Workspace.Slug == _slug).OrderBy(record => record.AskedAt).ToListAsync();
        Assert.Equal(["Answer 1", "Answer 2", "Answer 3"], records.Select(record => record.Answer!));
        Assert.Equal(("Question 1", 100L, 20L), (records[0].Question, records[0].InputTokens, records[0].OutputTokens));
    }

    [Fact]
    public async Task Is_only_for_admins_of_clients_that_want_it()
    {
        var member = await SignUpAsync(_factory, _slug, Role.Member);
        var without = await SignUpAsync(_factory, $"{_slug}-2", Role.Admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Path, new { question = "Hello" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await without.PostAsJsonAsync(Path, new { question = "Hello" })).StatusCode);
        Assert.Equal((false, true), await GetStatusAsync(without));
        Assert.Equal((true, true), await GetStatusAsync(_admin));
        Assert.Empty(_claude.Requests);
    }

    [Fact]
    public async Task Says_so_when_there_is_no_key()
    {
        var admin = await SignUpAsync(CreateFactory(""), _slug, Role.Admin);

        Assert.Equal((true, false), await GetStatusAsync(admin));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.PostAsJsonAsync(Path, new { question = "Hello" })).StatusCode);
        Assert.Empty(_claude.Requests);
    }

    private WebApplicationFactory<Program> CreateFactory(string apiKey) => factory.WithWebHostBuilder(builder => builder
        .UseEnvironment("Testing")
        .UseSetting("Indeo:ApiKey", apiKey)
        .UseSetting("Indeo:BaseUrl", _claude.Url)
        .UseSetting("Indeo:RequestsPerDay", "3")
        .UseSetting($"Clients:Items:{_slug}:Name", "Test Client")
        .UseSetting($"Clients:Items:{_slug}:HasIndeo", "true"));

    private static async Task<HttpClient> SignUpAsync(WebApplicationFactory<Program> app, string slug, Role role)
    {
        var client = app.CreateClient();
        var token = await TestInvitations.CreateAsync(app.Services, slug, $"test-{Guid.NewGuid():N}@example.com", role);
        var response = await client.PostAsJsonAsync("/api/auth/signup", new { token, name = "Test", password = "Correct-Horse-1" });
        response.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> CreateListAsync(HttpClient client, string name, string[] values)
    {
        var response = await client.PostAsJsonAsync("/api/lists", new
        {
            name,
            type = "dropdown",
            columns = new[] { "Country" },
            rows = values.Select(value => new[] { value }),
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> CreatePatternAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/patterns", new { name, elements = new[] { new { type = "constant", value = "WEB" } } });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string DraftPattern(string target, string name, string elements) => $$"""
        { "target": "{{target}}", "name": "{{name}}", "description": null, "elements": [{{elements}}], "delimiter": "-",
          "is_unlocked": false, "requires_uniqueness": true, "reply": "Here is a draft." }
        """;

    private static IEnumerable<string?> ElementTypes(JsonElement pattern) =>
        pattern.GetProperty("elements").EnumerateArray().Select(element => element.GetProperty("type").GetString());

    private async Task<JsonElement> AskAsync(string question, object? openList = null, object[]? earlier = null, object? openPattern = null, object? openFieldSet = null)
    {
        var response = await _admin.PostAsJsonAsync(Path, new { question, openList, openPattern, openFieldSet, earlier = earlier ?? [] });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<(bool, bool)> GetStatusAsync(HttpClient client)
    {
        var status = await client.GetFromJsonAsync<JsonElement>(Path);
        return (status.GetProperty("isEnabled").GetBoolean(), status.GetProperty("isConnected").GetBoolean());
    }

    private JsonNode LastToolResult() => _claude.Requests[^1]["messages"]!.AsArray()[^1]!["content"]![0]!;

    private static string[][] Rows(JsonElement list) => list.GetProperty("rows").Deserialize<string[][]>()!;
}

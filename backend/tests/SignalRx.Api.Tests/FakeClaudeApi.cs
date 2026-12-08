using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SignalRx.Api.Tests;

/// <summary>Stands in for the Claude API: records each request and gives the next scripted response.</summary>
public sealed class FakeClaudeApi : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<(int Status, string Body)> _responses = new();

    private FakeClaudeApi()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _app.MapPost("/v1/messages", async (HttpRequest request) =>
        {
            Requests.Add((await JsonNode.ParseAsync(request.Body))!);
            Keys.Add(request.Headers.Authorization.ToString());
            var (status, body) = _responses.TryDequeue(out var next) ? next : (500, "{}");
            return Results.Text(body, "application/json", statusCode: status);
        });
    }

    public List<JsonNode> Requests { get; } = [];

    public List<string> Keys { get; } = [];

    public string Url => _app.Urls.Single();

    public static async Task<FakeClaudeApi> StartAsync()
    {
        var api = new FakeClaudeApi();
        await api._app.StartAsync();
        return api;
    }

    public void Say(string text, string stopReason = "end_turn") =>
        Respond(stopReason, new JsonObject { ["type"] = "text", ["text"] = text, ["citations"] = null });

    public void Use(string tool, string input) =>
        Respond("tool_use",
            new JsonObject { ["type"] = "thinking", ["thinking"] = "", ["signature"] = "signed" },
            new JsonObject
            {
                ["type"] = "tool_use",
                ["id"] = $"toolu_{Guid.NewGuid():N}",
                ["name"] = tool,
                ["input"] = JsonNode.Parse(input),
                ["caller"] = new JsonObject { ["type"] = "direct" },
            });

    public void Fail(int status, string type) => _responses.Enqueue((status, new JsonObject
    {
        ["type"] = "error",
        ["error"] = new JsonObject { ["type"] = type, ["message"] = "Scripted error" },
    }.ToJsonString()));

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private void Respond(string stopReason, params JsonNode[] content) => _responses.Enqueue((200, new JsonObject
    {
        ["id"] = "msg_test",
        ["type"] = "message",
        ["role"] = "assistant",
        ["model"] = "claude-opus-5-5",
        ["content"] = new JsonArray(content),
        ["stop_reason"] = stopReason,
        ["stop_sequence"] = null,
        ["usage"] = new JsonObject { ["input_tokens"] = 100, ["output_tokens"] = 20 },
    }.ToJsonString()));
}

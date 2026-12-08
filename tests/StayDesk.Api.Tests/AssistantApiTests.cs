using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StayDesk.Api.Contracts;

namespace StayDesk.Api.Tests;

[Collection(MySqlCollection.Name)]
public sealed class AssistantApiTests(MySqlFixture mysql)
{
    [Fact]
    public async Task Returns_503_when_no_api_key_is_configured()
    {
        await using var factory = new StayDeskFactory(mysql);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/assistant/chat", Ask("Any rooms tonight?"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Runs_the_tool_the_model_asks_for_and_answers_with_real_availability()
    {
        var model = new ScriptedChatClient();
        await using var factory = new StayDeskFactory(
            mysql,
            services =>
            {
                // Swap the real provider for a scripted model, but keep the real function-invocation pipeline.
                services.RemoveAll<IChatClient>();
                services.AddChatClient(model).UseFunctionInvocation();
            },
            assistantKey: "test-key");
        await factory.AddRoomTypeAsync("STD", rooms: 3, rate: 120m);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/assistant/chat", Ask("Do you have a room tonight for two?"));

        response.EnsureSuccessStatusCode();
        var reply = await factory.ReadAsync<ChatReply>(response);
        Assert.Contains("\"roomsLeft\":3", reply.Reply);
        Assert.Contains("search_availability", model.ToolsOffered);
    }

    private static ChatRequest Ask(string question) => new([new ChatTurnDto("user", question)]);

    /// <summary>
    /// Plays a model: the first call asks for search_availability, the second answers with the tool result
    /// it was given. Proves the tools are wired through function invocation without calling a real LLM.
    /// </summary>
    private sealed class ScriptedChatClient : IChatClient
    {
        public List<string> ToolsOffered { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var toolResult = messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().LastOrDefault();
            if (toolResult is null)
            {
                ToolsOffered.AddRange(options?.Tools?.Select(t => t.Name) ?? []);
                var today = StayDeskFactory.Today;
                var call = new FunctionCallContent("call-1", "search_availability", new Dictionary<string, object?>
                {
                    ["arrival"] = today.ToString("yyyy-MM-dd"),
                    ["departure"] = today.AddDays(1).ToString("yyyy-MM-dd"),
                    ["adults"] = 2,
                });
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])));
            }

            var json = System.Text.Json.JsonSerializer.Serialize(toolResult.Result);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, $"Availability: {json}")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = await GetResponseAsync(messages, options, cancellationToken);
            foreach (var update in response.ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
            // Nothing to release.
        }
    }
}

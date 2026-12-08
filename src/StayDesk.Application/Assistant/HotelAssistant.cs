using System.Globalization;
using Microsoft.Extensions.AI;
using StayDesk.Application.Abstractions;

namespace StayDesk.Application.Assistant;

public sealed record ChatTurn(string Role, string Content);

/// <summary>
/// A front-desk assistant. The API is stateless, so the client sends the conversation each time.
/// The injected <see cref="IChatClient"/> is wrapped in function invocation, which runs the tool calls
/// the model asks for and feeds the results back until the model answers in text.
/// </summary>
public sealed class HotelAssistant(IChatClient chatClient, AssistantTools tools, TimeProvider clock)
{
    private const int MaxTurns = 20;

    public async Task<string> ReplyAsync(IReadOnlyList<ChatTurn> conversation, CancellationToken ct)
    {
        List<ChatMessage> messages = [new(ChatRole.System, SystemPrompt())];
        messages.AddRange(conversation
            .TakeLast(MaxTurns)
            .Select(turn => new ChatMessage(
                string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? ChatRole.Assistant : ChatRole.User,
                turn.Content)));

        var options = new ChatOptions
        {
            Temperature = 0.2f,
            Tools =
            [
                AIFunctionFactory.Create(tools.SearchAvailability, "search_availability"),
                AIFunctionFactory.Create(tools.GetTodayOverview, "get_today_overview"),
                AIFunctionFactory.Create(tools.FindReservations, "find_reservations"),
                AIFunctionFactory.Create(tools.CreateReservation, "create_reservation"),
            ],
        };

        var response = await chatClient.GetResponseAsync(messages, options, ct);
        return response.Text;
    }

    private string SystemPrompt() => $"""
        You are the front-desk assistant of StayDesk, a small hotel. Today is {clock.Today().ToString("dddd yyyy-MM-dd", CultureInfo.InvariantCulture)}.
        Answer staff questions about availability, prices, today's arrivals and departures, and existing reservations.
        Calendar for the next two weeks (use it, never compute weekdays yourself):
        {Calendar()}
        Rules:
        - Never guess availability, prices or reservation details: always call a tool and use its result.
        - Resolve relative dates with the calendar ("Friday" = the first Friday after today, "two nights" = departure two days after arrival); departure is the check-out date.
        - Before calling create_reservation, repeat room type, dates, total price and guest details, and wait for an explicit yes.
        - If a tool returns an error, explain it plainly and suggest an alternative.
        - Be brief. Use prices in EUR.
        """;

    // Language models are unreliable at weekday arithmetic, so the prompt lists real dates.
    private string Calendar()
    {
        var today = clock.Today();
        return string.Join(", ", Enumerable.Range(0, 14).Select(i => today.AddDays(i).ToString("ddd yyyy-MM-dd", CultureInfo.InvariantCulture)));
    }
}

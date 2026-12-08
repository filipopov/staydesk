using System.ClientModel;
using Microsoft.AspNetCore.Mvc;
using StayDesk.Api.Contracts;
using StayDesk.Application.Assistant;

namespace StayDesk.Api.Controllers;

[ApiController]
[Route("api/assistant")]
public sealed class AssistantController(IServiceProvider services, ILogger<AssistantController> logger) : ControllerBase
{
    [HttpPost("chat")]
    [ProducesResponseType<ChatReply>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ChatReply>> Chat(ChatRequest request, CancellationToken ct)
    {
        // Only registered when an API key is configured (see Infrastructure.DependencyInjection).
        var assistant = services.GetService<HotelAssistant>();
        if (assistant is null)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Assistant not configured",
                detail: "Set Assistant:ApiKey (and optionally Assistant:Endpoint and Assistant:Model) to enable it.");
        }

        try
        {
            var reply = await assistant.ReplyAsync(request.Messages.Select(m => new ChatTurn(m.Role, m.Content)).ToList(), ct);
            return new ChatReply(reply);
        }
        catch (Exception ex) when (ex is ClientResultException or HttpRequestException)
        {
            logger.LogWarning(ex, "The language model provider failed");
            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "Assistant provider error",
                detail: "The language model did not answer. Check the API key, model name and endpoint.");
        }
    }
}

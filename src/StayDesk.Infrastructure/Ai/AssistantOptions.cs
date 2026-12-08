namespace StayDesk.Infrastructure.Ai;

/// <summary>
/// Any OpenAI-compatible chat endpoint: Azure OpenAI (…/openai/v1), OpenAI, Groq, or a local Ollama.
/// Bound from the "Assistant" configuration section.
/// </summary>
public sealed class AssistantOptions
{
    public const string Section = "Assistant";

    public string Endpoint { get; set; } = "https://api.groq.com/openai/v1";

    public string Model { get; set; } = "llama-3.3-70b-versatile";

    public string? ApiKey { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}

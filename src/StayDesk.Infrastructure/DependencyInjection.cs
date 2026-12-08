using System.ClientModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;
using StayDesk.Application.Abstractions;
using StayDesk.Application.Assistant;
using StayDesk.Infrastructure.Ai;
using StayDesk.Infrastructure.Persistence;

namespace StayDesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // The connection string is read when the DbContext is built, not at registration,
        // so tests and environments can override it late.
        services.AddDbContext<StayDeskDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("StayDesk")
                ?? throw new InvalidOperationException("Connection string 'StayDesk' is missing.");
            options.UseMySQL(connectionString);
        });
        services.AddScoped<IStayDeskDb>(sp => sp.GetRequiredService<StayDeskDbContext>());

        AddAssistant(services, configuration);
        return services;
    }

    private static void AddAssistant(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(AssistantOptions.Section);
        var options = new AssistantOptions { ApiKey = section["ApiKey"] };
        options.Endpoint = section["Endpoint"] is { Length: > 0 } endpoint ? endpoint : options.Endpoint;
        options.Model = section["Model"] is { Length: > 0 } model ? model : options.Model;
        if (!options.IsConfigured)
        {
            // No key, no assistant: the endpoint answers 503 and the rest of the app works as usual.
            return;
        }

        var openAi = new OpenAIClient(
            new ApiKeyCredential(options.ApiKey!),
            new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint) });

        services
            .AddChatClient(openAi.GetChatClient(options.Model).AsIChatClient())
            .UseFunctionInvocation()
            .UseLogging();

        services.AddScoped<HotelAssistant>();
    }
}

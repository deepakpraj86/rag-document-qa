using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using Microsoft.SemanticKernel.Connectors.Ollama;
using Microsoft.SemanticKernel.Embeddings;

namespace RagDocumentQa.Api.Rag;

public sealed class SemanticKernelEmbeddingService(ITextEmbeddingGenerationService generator) : IEmbeddingService
{
    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct)
    {
        var result = await generator.GenerateEmbeddingsAsync(texts.ToList(), cancellationToken: ct);
        return result.Select(v => v.Span.ToArray()).ToList();
    }
}

public sealed class SemanticKernelChatService(IChatCompletionService chat) : IChatService
{
    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct)
    {
        var history = new ChatHistory();
        history.AddSystemMessage(systemPrompt);
        history.AddUserMessage(userPrompt);

        var reply = await chat.GetChatMessageContentAsync(history, cancellationToken: ct);
        return reply.Content ?? string.Empty;
    }
}

public static class ModelRegistration
{
    /// <summary>
    /// Registers chat and embedding services backed by Semantic Kernel.
    /// Provider is chosen by <c>Models:Provider</c>: "Ollama" (default, local) or "AzureOpenAI".
    /// The Azure key is read from configuration only: user-secrets or the AzureOpenAI__ApiKey environment variable.
    /// </summary>
    public static IServiceCollection AddRagModels(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Models:Provider"] ?? "Ollama";
        var builder = Kernel.CreateBuilder();

        switch (provider)
        {
            case "Ollama":
            {
                var section = configuration.GetSection("Ollama");
                var endpoint = new Uri(section["Endpoint"] ?? "http://localhost:11434");
                var chatModel = section["ChatModel"] ?? "llama3.2";
                var embeddingModel = section["EmbeddingModel"] ?? "nomic-embed-text";
                builder.AddOllamaChatCompletion(chatModel, endpoint);
                builder.AddOllamaTextEmbeddingGeneration(embeddingModel, endpoint);
                break;
            }
            case "AzureOpenAI":
            {
                var section = configuration.GetSection("AzureOpenAI");
                var endpoint = Required(section, "Endpoint");
                var apiKey = Required(section, "ApiKey",
                    "Use dotnet user-secrets or the AzureOpenAI__ApiKey environment variable.");
                builder.AddAzureOpenAIChatCompletion(Required(section, "ChatDeployment"), endpoint, apiKey);
                builder.AddAzureOpenAITextEmbeddingGeneration(Required(section, "EmbeddingDeployment"), endpoint, apiKey);
                break;
            }
            default:
                throw new InvalidOperationException($"Unknown Models:Provider '{provider}'. Use 'Ollama' or 'AzureOpenAI'.");
        }

        var kernel = builder.Build();
        services.AddSingleton<IEmbeddingService>(_ =>
            new SemanticKernelEmbeddingService(kernel.GetRequiredService<ITextEmbeddingGenerationService>()));
        services.AddSingleton<IChatService>(_ =>
            new SemanticKernelChatService(kernel.GetRequiredService<IChatCompletionService>()));
        return services;
    }

    private static string Required(IConfigurationSection section, string key, string? hint = null)
    {
        var value = section[key];
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{section.Key}:{key} is not set. {hint}".TrimEnd());
        return value;
    }
}

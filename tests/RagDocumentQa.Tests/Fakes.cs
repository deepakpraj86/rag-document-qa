using RagDocumentQa.Api.Rag;

namespace RagDocumentQa.Tests;

/// <summary>Deterministic bag-of-words embedding: texts that share words get similar vectors.</summary>
public sealed class FakeEmbeddingService : IEmbeddingService
{
    public const int Dimensions = 64;

    public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<float[]>>(texts.Select(Vectorize).ToList());

    public static float[] Vectorize(string text)
    {
        var vector = new float[Dimensions];
        foreach (var raw in text.ToLowerInvariant().Split(' ', '\n', '\t', '.', ',', '?', '!'))
        {
            if (raw.Length == 0) continue;
            // Stable hash so the same word always maps to the same dimension within a test run.
            var bucket = (int)((uint)raw.GetHashCode() % Dimensions);
            vector[bucket] += 1f;
        }
        return vector;
    }
}

/// <summary>Records the prompts it receives and returns a canned reply.</summary>
public sealed class FakeChatService : IChatService
{
    public List<(string System, string User)> Calls { get; } = [];

    public string Reply { get; set; } = "The answer is in the notes [1].";

    public Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct)
    {
        Calls.Add((systemPrompt, userPrompt));
        return Task.FromResult(Reply);
    }
}

using Microsoft.Extensions.Options;

namespace RagDocumentQa.Api.Rag;

/// <summary>Turns text into embedding vectors. Implemented over Semantic Kernel in production; faked in tests.</summary>
public interface IEmbeddingService
{
    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct);
}

/// <summary>Runs a single chat completion. Implemented over Semantic Kernel in production; faked in tests.</summary>
public interface IChatService
{
    Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct);
}

public sealed class RagOptions
{
    public int ChunkSize { get; set; } = 800;
    public int ChunkOverlap { get; set; } = 120;
    public int TopK { get; set; } = 4;
    /// <summary>Chunks scoring below this cosine similarity are ignored, so off-topic questions get no citations.</summary>
    public float MinScore { get; set; } = 0.3f;
    public int MaxUploadBytes { get; set; } = 1_048_576;
}

public sealed class DocumentService(IEmbeddingService embeddings, IVectorStore store, IOptions<RagOptions> options)
{
    private readonly RagOptions _options = options.Value;

    public async Task<DocumentInfo> IngestAsync(string source, string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        var chunks = TextChunker.Split(text, _options.ChunkSize, _options.ChunkOverlap);
        if (chunks.Count == 0) throw new ArgumentException("The document contains no text.", nameof(text));

        var vectors = await embeddings.EmbedAsync(chunks.Select(c => c.Text).ToList(), ct);
        if (vectors.Count != chunks.Count)
            throw new InvalidOperationException("The embedding service returned a different number of vectors than chunks.");

        var documentId = Guid.NewGuid().ToString("N");
        store.AddRange(chunks.Select((c, i) => new StoredChunk(documentId, source, c.Index, c.Text, vectors[i])));
        return new DocumentInfo(documentId, source, chunks.Count);
    }

    public IReadOnlyList<DocumentInfo> List() => store.ListDocuments();

    public bool Delete(string documentId) => store.RemoveDocument(documentId);
}

public sealed record Citation(int Number, string Source, int ChunkIndex, string Excerpt, float Score);

public sealed record Answer(string Text, IReadOnlyList<Citation> Citations);

public sealed class QaService(IEmbeddingService embeddings, IVectorStore store, IChatService chat, IOptions<RagOptions> options)
{
    private const int MaxQuestionLength = 1000;
    private const int ExcerptLength = 200;

    private static readonly string SystemPrompt =
        "You answer questions using only the numbered sources provided. " +
        "Cite the sources you use inline as [1], [2], and so on. " +
        "If the sources do not contain the answer, say that you cannot answer from the documents. " +
        "Do not use outside knowledge.";

    private readonly RagOptions _options = options.Value;

    public async Task<Answer> AskAsync(string question, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);
        if (question.Length > MaxQuestionLength)
            throw new ArgumentException($"Questions are limited to {MaxQuestionLength} characters.", nameof(question));

        var queryVector = (await embeddings.EmbedAsync([question], ct))[0];
        var hits = store.Search(queryVector, _options.TopK)
            .Where(h => h.Score >= _options.MinScore)
            .ToList();

        // No relevant text: do not ask the model to guess.
        if (hits.Count == 0)
            return new Answer("I could not find anything in the uploaded documents that answers that question.", []);

        var sources = string.Join("\n\n", hits.Select((h, i) =>
            $"[{i + 1}] (from {h.Chunk.Source})\n{h.Chunk.Text}"));
        var userPrompt = $"Sources:\n{sources}\n\nQuestion: {question}";

        var text = await chat.CompleteAsync(SystemPrompt, userPrompt, ct);

        var citations = hits.Select((h, i) => new Citation(
            Number: i + 1,
            Source: h.Chunk.Source,
            ChunkIndex: h.Chunk.Index,
            Excerpt: h.Chunk.Text.Length <= ExcerptLength ? h.Chunk.Text : h.Chunk.Text[..ExcerptLength] + "…",
            Score: h.Score)).ToList();

        return new Answer(text.Trim(), citations);
    }
}

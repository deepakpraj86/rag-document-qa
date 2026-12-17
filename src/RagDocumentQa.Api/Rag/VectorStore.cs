namespace RagDocumentQa.Api.Rag;

public sealed record StoredChunk(string DocumentId, string Source, int Index, string Text, float[] Vector);

public sealed record SearchHit(StoredChunk Chunk, float Score);

public sealed record DocumentInfo(string Id, string Source, int ChunkCount);

public interface IVectorStore
{
    void AddRange(IEnumerable<StoredChunk> chunks);
    IReadOnlyList<SearchHit> Search(float[] query, int topK);
    bool RemoveDocument(string documentId);
    IReadOnlyList<DocumentInfo> ListDocuments();
}

/// <summary>
/// Keeps every chunk vector in memory and ranks them by cosine similarity.
/// Fine for a personal-scale demo; a real deployment would use a vector database.
/// </summary>
public sealed class InMemoryVectorStore : IVectorStore
{
    private readonly object _lock = new();
    private readonly List<StoredChunk> _chunks = [];

    public void AddRange(IEnumerable<StoredChunk> chunks)
    {
        lock (_lock)
        {
            foreach (var chunk in chunks)
            {
                if (_chunks.Count > 0 && _chunks[0].Vector.Length != chunk.Vector.Length)
                    throw new InvalidOperationException(
                        $"Embedding size {chunk.Vector.Length} does not match the store's size {_chunks[0].Vector.Length}.");
                _chunks.Add(chunk);
            }
        }
    }

    public IReadOnlyList<SearchHit> Search(float[] query, int topK)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (topK <= 0) throw new ArgumentOutOfRangeException(nameof(topK), "Must be positive.");

        lock (_lock)
        {
            if (_chunks.Count > 0 && _chunks[0].Vector.Length != query.Length)
                throw new ArgumentException("Query vector size does not match the stored vectors.", nameof(query));

            return _chunks
                .Select(c => new SearchHit(c, CosineSimilarity(query, c.Vector)))
                .OrderByDescending(h => h.Score)
                .Take(topK)
                .ToList();
        }
    }

    public bool RemoveDocument(string documentId)
    {
        lock (_lock)
        {
            return _chunks.RemoveAll(c => c.DocumentId == documentId) > 0;
        }
    }

    public IReadOnlyList<DocumentInfo> ListDocuments()
    {
        lock (_lock)
        {
            return _chunks
                .GroupBy(c => c.DocumentId)
                .Select(g => new DocumentInfo(g.Key, g.First().Source, g.Count()))
                .ToList();
        }
    }

    public static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length) throw new ArgumentException("Vectors must have the same length.");

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0 || normB == 0) return 0f;
        return (float)(dot / (Math.Sqrt(normA) * Math.Sqrt(normB)));
    }
}

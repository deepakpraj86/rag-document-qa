using RagDocumentQa.Api.Rag;
using Xunit;

namespace RagDocumentQa.Tests;

public class VectorStoreTests
{
    private static StoredChunk Chunk(string doc, string text, params float[] vector) =>
        new(doc, $"{doc}.txt", 0, text, vector);

    [Fact]
    public void Search_ranks_chunks_by_cosine_similarity()
    {
        var store = new InMemoryVectorStore();
        store.AddRange([
            Chunk("a", "orthogonal", 0f, 1f),
            Chunk("b", "identical", 1f, 0f),
            Chunk("c", "diagonal", 1f, 1f),
        ]);

        var hits = store.Search([1f, 0f], topK: 3);

        Assert.Equal(["identical", "diagonal", "orthogonal"], hits.Select(h => h.Chunk.Text));
        Assert.Equal(1f, hits[0].Score, precision: 4);
        Assert.Equal(0f, hits[2].Score, precision: 4);
    }

    [Fact]
    public void Search_returns_at_most_topK_hits()
    {
        var store = new InMemoryVectorStore();
        store.AddRange(Enumerable.Range(0, 10).Select(i => Chunk("d", $"c{i}", 1f, i)));

        Assert.Equal(3, store.Search([1f, 1f], topK: 3).Count);
    }

    [Fact]
    public void RemoveDocument_removes_only_that_document()
    {
        var store = new InMemoryVectorStore();
        store.AddRange([Chunk("keep", "x", 1f, 0f), Chunk("drop", "y", 0f, 1f), Chunk("drop", "z", 1f, 1f)]);

        Assert.True(store.RemoveDocument("drop"));

        var remaining = Assert.Single(store.ListDocuments());
        Assert.Equal("keep", remaining.Id);
        Assert.False(store.RemoveDocument("drop"));
    }

    [Fact]
    public void AddRange_rejects_vectors_of_a_different_size()
    {
        var store = new InMemoryVectorStore();
        store.AddRange([Chunk("a", "x", 1f, 0f)]);

        Assert.Throws<InvalidOperationException>(() => store.AddRange([Chunk("b", "y", 1f, 0f, 0f)]));
    }

    [Fact]
    public void Zero_vectors_score_zero_instead_of_NaN()
    {
        Assert.Equal(0f, InMemoryVectorStore.CosineSimilarity([0f, 0f], [1f, 1f]));
    }
}

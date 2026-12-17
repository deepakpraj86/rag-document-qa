using Microsoft.Extensions.Options;
using RagDocumentQa.Api.Rag;
using Xunit;

namespace RagDocumentQa.Tests;

public class RagServiceTests
{
    private const string Notes =
        "The quarterly review is on Friday at ten in the small meeting room. " +
        "Bring the signed budget forms and the vendor list.";

    private static RagOptions Options(float minScore = 0.1f) => new()
    {
        ChunkSize = 800,
        ChunkOverlap = 100,
        TopK = 3,
        MinScore = minScore,
    };

    private static (DocumentService docs, QaService qa, InMemoryVectorStore store, FakeChatService chat) Build(float minScore = 0.1f)
    {
        var opts = Microsoft.Extensions.Options.Options.Create(Options(minScore));
        var store = new InMemoryVectorStore();
        var embeddings = new FakeEmbeddingService();
        var chat = new FakeChatService();
        return (
            new DocumentService(embeddings, store, opts),
            new QaService(embeddings, store, chat, opts),
            store,
            chat);
    }

    [Fact]
    public async Task Ingest_stores_chunks_under_one_document()
    {
        var (docs, _, store, _) = Build();

        var info = await docs.IngestAsync("notes.txt", Notes, CancellationToken.None);

        Assert.Equal("notes.txt", info.Source);
        Assert.True(info.ChunkCount >= 1);
        var listed = Assert.Single(docs.List());
        Assert.Equal(info.Id, listed.Id);
        Assert.Equal(info.ChunkCount, listed.ChunkCount);
    }

    [Fact]
    public async Task Ingest_rejects_empty_text()
    {
        var (docs, _, _, _) = Build();

        await Assert.ThrowsAsync<ArgumentException>(() => docs.IngestAsync("empty.txt", "   ", CancellationToken.None));
    }

    [Fact]
    public async Task Answer_cites_retrieved_sources_by_number()
    {
        var (docs, qa, _, chat) = Build();
        await docs.IngestAsync("notes.txt", Notes, CancellationToken.None);

        var answer = await qa.AskAsync("When is the quarterly review?", CancellationToken.None);

        Assert.Equal("The answer is in the notes [1].", answer.Text);
        Assert.NotEmpty(answer.Citations);
        var first = answer.Citations[0];
        Assert.Equal(1, first.Number);
        Assert.Equal("notes.txt", first.Source);
        Assert.All(answer.Citations, c => Assert.Equal("notes.txt", c.Source));

        var call = Assert.Single(chat.Calls);
        Assert.Contains("[1] (from notes.txt)", call.User);
        Assert.Contains("When is the quarterly review?", call.User);
        Assert.Contains("only the numbered sources", call.System);
    }

    [Fact]
    public async Task No_relevant_chunks_means_no_model_call_and_no_citations()
    {
        var (docs, qa, _, chat) = Build(minScore: 0.99f);
        await docs.IngestAsync("notes.txt", Notes, CancellationToken.None);

        var answer = await qa.AskAsync("What is the capital of France?", CancellationToken.None);

        Assert.Empty(answer.Citations);
        Assert.Empty(chat.Calls);
        Assert.Contains("could not find", answer.Text);
    }

    [Fact]
    public async Task Asking_with_no_documents_does_not_call_the_model()
    {
        var (_, qa, _, chat) = Build();

        var answer = await qa.AskAsync("Anything?", CancellationToken.None);

        Assert.Empty(answer.Citations);
        Assert.Empty(chat.Calls);
    }

    [Fact]
    public async Task Overlong_questions_are_rejected()
    {
        var (_, qa, _, _) = Build();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            qa.AskAsync(new string('x', 1001), CancellationToken.None));
    }

    [Fact]
    public async Task Delete_removes_the_document_from_answers()
    {
        var (docs, qa, _, chat) = Build();
        var info = await docs.IngestAsync("notes.txt", Notes, CancellationToken.None);

        Assert.True(docs.Delete(info.Id));
        var answer = await qa.AskAsync("When is the quarterly review?", CancellationToken.None);

        Assert.Empty(answer.Citations);
        Assert.Empty(chat.Calls);
    }
}

using RagDocumentQa.Api.Rag;
using Xunit;

namespace RagDocumentQa.Tests;

public class TextChunkerTests
{
    [Fact]
    public void Empty_or_whitespace_text_produces_no_chunks()
    {
        Assert.Empty(TextChunker.Split(""));
        Assert.Empty(TextChunker.Split("   \n\t  "));
    }

    [Fact]
    public void Short_text_becomes_one_chunk()
    {
        var chunks = TextChunker.Split("A short note.", maxChars: 800, overlapChars: 100);

        var chunk = Assert.Single(chunks);
        Assert.Equal(0, chunk.Index);
        Assert.Equal("A short note.", chunk.Text);
    }

    [Fact]
    public void Long_text_is_split_into_chunks_no_longer_than_the_limit()
    {
        var text = string.Join(' ', Enumerable.Range(0, 400).Select(i => $"word{i}"));

        var chunks = TextChunker.Split(text, maxChars: 200, overlapChars: 40);

        Assert.True(chunks.Count > 5);
        Assert.All(chunks, c => Assert.True(c.Text.Length <= 200, $"chunk {c.Index} is {c.Text.Length} chars"));
        Assert.Equal(Enumerable.Range(0, chunks.Count), chunks.Select(c => c.Index));
    }

    [Fact]
    public void Consecutive_chunks_overlap()
    {
        var text = string.Join(' ', Enumerable.Range(0, 400).Select(i => $"token{i}"));

        var chunks = TextChunker.Split(text, maxChars: 200, overlapChars: 60);

        for (var i = 0; i < chunks.Count - 1; i++)
        {
            var lastWord = chunks[i].Text.Split(' ').Last();
            Assert.Contains(lastWord, chunks[i + 1].Text);
        }
    }

    [Fact]
    public void Chunks_never_split_a_word()
    {
        var text = string.Join(' ', Enumerable.Repeat("alpha", 300));

        var chunks = TextChunker.Split(text, maxChars: 97, overlapChars: 30);

        Assert.All(chunks, c => Assert.All(c.Text.Split(' '), word => Assert.Equal("alpha", word)));
    }

    [Fact]
    public void Overlap_must_be_smaller_than_chunk_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextChunker.Split("text", maxChars: 100, overlapChars: 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextChunker.Split("text", maxChars: 100, overlapChars: -1));
    }
}

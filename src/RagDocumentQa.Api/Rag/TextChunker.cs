namespace RagDocumentQa.Api.Rag;

public sealed record TextChunk(int Index, string Text);

/// <summary>
/// Splits text into overlapping windows of roughly <c>maxChars</c> characters.
/// Each window ends on a whitespace boundary when one exists near the end of the window,
/// so words are rarely cut in half.
/// </summary>
public static class TextChunker
{
    public static IReadOnlyList<TextChunk> Split(string text, int maxChars = 800, int overlapChars = 120)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxChars <= 0) throw new ArgumentOutOfRangeException(nameof(maxChars), "Must be positive.");
        if (overlapChars < 0 || overlapChars >= maxChars)
            throw new ArgumentOutOfRangeException(nameof(overlapChars), "Must be >= 0 and smaller than maxChars.");

        var normalized = text.Replace("\r\n", "\n").Trim();
        var chunks = new List<TextChunk>();
        if (normalized.Length == 0) return chunks;

        var start = 0;
        while (start < normalized.Length)
        {
            var end = Math.Min(start + maxChars, normalized.Length);
            if (end < normalized.Length)
            {
                // Look for a break in the last quarter of the window only, so chunks stay close to maxChars.
                var minEnd = start + (maxChars * 3 / 4);
                var breakAt = normalized.LastIndexOfAny([' ', '\n'], end - 1, end - minEnd);
                if (breakAt >= minEnd) end = breakAt;
            }

            var piece = normalized[start..end].Trim();
            if (piece.Length > 0) chunks.Add(new TextChunk(chunks.Count, piece));

            if (end >= normalized.Length) break;
            var next = end - overlapChars;
            start = next > start ? next : end;

            // The overlap point can land mid-word; move forward to the next word start.
            if (start > 0 && start < end && !char.IsWhiteSpace(normalized[start - 1]))
            {
                var space = normalized.IndexOfAny([' ', '\n'], start, end - start);
                if (space >= 0) start = space + 1;
            }
        }

        return chunks;
    }
}

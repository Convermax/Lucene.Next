namespace Lucene.Codecs;

/// <summary>
/// Holder for per-term statistics.
/// </summary>
/// <param name="DocFreq">How many documents have at least one occurrence of this term.</param>
/// <param name="TotalTermFreq">Total number of times this term occurs across all documents in the field.</param>
public record TermStats(int DocFreq, long TotalTermFreq)
{
}

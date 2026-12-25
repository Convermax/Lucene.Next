using Lucene.Search;

namespace Lucene.Queries.Payloads;

/// <summary>
/// An abstract class that defines a way for PayloadScoreQuery instances to transform the cumulative
/// effects of payload scores for a document.
/// </summary>
/// <remarks>
/// <para>See <c>Lucene.Queries.Payloads.PayloadScoreQuery</c> (for more information)</para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public abstract class PayloadFunction
{
    /// <summary>
    /// Calculate the score up to this point for this doc and field
    /// </summary>
    /// <param name="docId">The current doc</param>
    /// <param name="field">The field</param>
    /// <param name="start">The start position of the matching Span</param>
    /// <param name="end">The end position of the matching Span</param>
    /// <param name="numPayloadsSeen">The number of payloads seen so far</param>
    /// <param name="currentScore">The current score so far</param>
    /// <param name="currentPayloadScore">The score for the current payload</param>
    /// <returns>The new current Score</returns>
    /// <seealso cref="Lucene.Queries.Spans.Spans"/>
    public abstract float GetCurrentScore(int docId, string field, int start, int end, int numPayloadsSeen, float currentScore, float currentPayloadScore);
    /// <summary>
    /// Calculate the final score for all the payloads seen so far for this doc/field
    /// </summary>
    /// <param name = "docId">The current doc</param>
    /// <param name = "field">The current field</param>
    /// <param name = "numPayloadsSeen">The total number of payloads seen on this document</param>
    /// <param name = "payloadScore">The raw score for those payloads</param>
    /// <returns>The final score for the payloads</returns>
    public abstract float GetDocScore(int docId, string field, int numPayloadsSeen, float payloadScore);
    public virtual Explanation Explain(int docId, string field, int numPayloadsSeen, float payloadScore)
    {
        return Explanation.Match(GetDocScore(docId, field, numPayloadsSeen, payloadScore), GetType().GetSimpleName() + ".docScore()");
    }

    public abstract override int GetHashCode();
    public abstract override bool Equals(object o);
}

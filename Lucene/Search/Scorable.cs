namespace Lucene.Search;

/// <summary>
/// Allows access to the score of a Query
/// </summary>
public abstract class Scorable
{
    /// <summary>
    /// Returns the score of the current document matching the query.
    /// </summary>
    public abstract float Score();
    /// <summary>
    /// <para>
    /// Returns the smoothing score of the current document matching the query. This score is used when
    /// the query/term does not appear in the document, and behaves like an idf. The smoothing score is
    /// particularly important when the Scorer returns a product of probabilities so that the document
    /// score does not go to zero when one probability is zero. This can return 0 or a smoothing score.
    /// </para>
    /// <para>
    /// Smoothing scores are described in many papers, including: Metzler, D. and Croft, W. B. ,
    /// "Combining the Language Model and Inference Network Approaches to Retrieval," Information
    /// Processing and Management Special Issue on Bayesian Networks and Information Retrieval, 40(5),
    /// pp.735-750.
    /// </para>
    /// </summary>
    public virtual float SmoothingScore(int docId)
    {
        return 0F;
    }

    /// <summary>
    /// <para>
    /// Optional method: Tell the scorer that its iterator may safely ignore all documents whose score
    /// is less than the given <c>minScore</c>. This is a no-op by default.
    /// </para>
    /// <para>
    /// This method may only be called from collectors that use <see cref="ScoreMode.TOP_SCORES"/>, and
    /// successive calls may only set increasing values of <c>minScore</c>.
    /// </para>
    /// </summary>
    public virtual void SetMinCompetitiveScore(float minScore)
    {
    }

    /// <summary>
    /// Returns child sub-scorers positioned on the current document
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual ICollection<ChildScorable> GetChildren()
    {
        return Collections.EmptyList<ChildScorable>();
    }

    /// <summary>
    /// <para>
    /// A child Scorer and its relationship to its parent. The meaning of the relationship depends upon
    /// the parent query.
    /// </para>
    /// <para>
    /// The relationship can be any string that makes sense to the parent Scorer.
    /// </para>
    /// </summary>
    /// <param name="child">Child Scorer. (note this is typically a direct child, and may itself also have
    ///     children).</param>
    /// <param name="relationship">An arbitrary string relating this scorer to the parent.</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public record ChildScorable(Scorable child, string relationship)
    {
    }
}

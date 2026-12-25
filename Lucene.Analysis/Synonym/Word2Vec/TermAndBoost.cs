using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

/// <summary>
/// Wraps a term and boost
/// </summary>
public record TermAndBoost
{
    public BytesRef Term;
    public float Boost;
    /// <summary>
    /// Creates a new TermAndBoost
    /// </summary>
    /// <param name="term">the term</param>
    /// <param name="boost">the boost</param>
    public TermAndBoost(BytesRef term, float boost)
    {
        this.Term = BytesRef.DeepCopyOf(term);
        this.Boost = boost;
    }
}

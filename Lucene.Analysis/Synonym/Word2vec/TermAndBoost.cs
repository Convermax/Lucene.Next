using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2vec;

public record TermAndBoost
{
    public BytesRef term;
    public float boost;
    /// <summary>
    /// Creates a new TermAndBoost
    /// </summary>
    public TermAndBoost(BytesRef term, float boost)
    {
        this.term = BytesRef.DeepCopyOf(term);
        this.boost = boost;
    }
}

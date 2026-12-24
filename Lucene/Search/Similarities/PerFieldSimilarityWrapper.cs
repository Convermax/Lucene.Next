using Lucene.Index;

namespace Lucene.Search.Similarities;

public abstract class PerFieldSimilarityWrapper : Similarity
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public PerFieldSimilarityWrapper()
    {
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        return Get(state.GetName()).ComputeNorm(state);
    }

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return Get(fieldStats.field).Scorer(boost, fieldStats, termStats);
    }

    /// <summary>
    /// Returns a {@link Similarity} for scoring a field.
    /// </summary>
    public abstract Similarity Get(string name);
    public Lucene.Search.Similarities.Similarity this[string name]
    {
        get
        {
            return Get(name);
        }
    }
}

using Lucene.Index;

namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Provides the ability to use a different <see cref="Similarity"/> for different fields.
/// </para>
/// <para>
/// Subclasses should implement <c>Get(string)</c> to return an appropriate Similarity (for
/// example, using field-specific parameter values) for the field.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        return Get(state.Name).ComputeNorm(state);
    }

    public override Similarity.SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return Get(fieldStats.Field).GetScorer(boost, fieldStats, termStats);
    }

    /// <summary>
    /// Returns a <see cref="Lucene.Search.Similarities.Similarity"/> for scoring a field.
    /// </summary>
    public abstract Similarity Get(string name);
    public Similarity this[string name]
    {
        get
        {
            return Get(name);
        }
    }
}

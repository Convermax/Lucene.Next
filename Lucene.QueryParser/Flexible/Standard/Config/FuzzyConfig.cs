using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Config;

/// <summary>
/// Configuration parameters for <see cref="FuzzyQuery"/>s
/// </summary>
public class FuzzyConfig
{
    private int prefixLength = FuzzyQuery.DefaultPrefixLength;
    private float minSimilarity = FuzzyQuery.DefaultMaxEdits;
    public FuzzyConfig()
    {
    }

    public virtual int PrefixLength
    {
        get => prefixLength;
        set => this.prefixLength = value;
    }

    public virtual float MinSimilarity
    {
        get => minSimilarity;
        set => this.minSimilarity = value;
    }
}

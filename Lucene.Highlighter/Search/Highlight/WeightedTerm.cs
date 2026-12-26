namespace Lucene.Search.Highlight;

/// <summary>
/// Lightweight class to hold term and a weight value used for scoring this term
/// </summary>
public class WeightedTerm
{
    internal float weight; // multiplier
    internal string term; // stemmed form

    public WeightedTerm(float weight, string term)
    {
        this.weight = weight;
        this.term = term;
    }

    /// <returns>the term value (stemmed)</returns>
    public virtual string Term
    {
        get => term;
        set => this.term = value;
    }

    /// <returns>the weight associated with this term</returns>
    public virtual float Weight
    {
        get => weight;
        set => this.weight = value;
    }
}

namespace Lucene.Search.Similarities;

public class ClassicSimilarity : TFIDFSimilarity
{
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    public ClassicSimilarity() : base()
    {
    }

    /// <summary>
    /// Primary constructor.
    /// </summary>
    public ClassicSimilarity(bool discountOverlaps) : base(discountOverlaps)
    {
    }

    /// <summary>
    /// Implemented as <code>1/sqrt(length)</code>.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public override float LengthNorm(int numTerms)
    {
        return (float)((1.0 / Math.Sqrt(numTerms)));
    }

    /// <summary>
    /// Implemented as <code>sqrt(freq)</code>.
    /// </summary>
    public override float Tf(float freq)
    {
        return (float)(Math.Sqrt(freq));
    }

    public override Explanation IdfExplain(FieldStats fieldStats, TermStats termStats)
    {
        long df = termStats.docFreq;
        long docCount = fieldStats.docCount;
        float idf = Idf(df, docCount);
        return Explanation.Match(idf, "idf, computed as log((docCount+1)/(docFreq+1)) + 1 from:", Explanation.Match(df, "docFreq, number of documents containing term"), Explanation.Match(docCount, "docCount, total number of documents with field"));
    }

    /// <summary>
    /// Implemented as <code>log((docCount+1)/(docFreq+1)) + 1</code>.
    /// </summary>
    public override float Idf(long docFreq, long docCount)
    {
        return (float)((Math.Log((docCount + 1) / (double)((docFreq + 1))) + 1.0));
    }

    public override string ToString()
    {
        return "ClassicSimilarity";
    }
}

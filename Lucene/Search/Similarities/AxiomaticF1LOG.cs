namespace Lucene.Search.Similarities;

/// <summary>
/// F1LOG is defined as Sum(tf(term_doc_freq)*ln(docLen)*IDF(term)) where IDF(t) = ln((N+1)/df(t))
/// N=total num of docs, df=doc freq
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AxiomaticF1LOG : Axiomatic
{
    /// <summary>
    /// Constructor setting s only, letting k and queryLen to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    public AxiomaticF1LOG(float s) : base(s)
    {
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public AxiomaticF1LOG() : base()
    {
    }

    public override string ToString()
    {
        return "F1LOG";
    }

    /// <summary>
    /// compute the term frequency component
    /// </summary>
    protected override double Tf(BasicStats stats, double freq, double docLen)
    {
        // otherwise gives negative scores for freqs < 1
        freq += 1;
        return 1 + Math.Log(1 + Math.Log(freq));
    }

    /// <summary>
    /// compute the document length component
    /// </summary>
    protected override double Ln(BasicStats stats, double freq, double docLen)
    {
        return (stats.GetAvgFieldLength() + this.s) / (stats.GetAvgFieldLength() + docLen * this.s);
    }

    /// <summary>
    /// compute the mixed term frequency and document length component
    /// </summary>
    protected override double Tfln(BasicStats stats, double freq, double docLen)
    {
        return 1.0;
    }

    /// <summary>
    /// compute the inverted document frequency component
    /// </summary>
    protected override double Idf(BasicStats stats, double freq, double docLen)
    {
        return Math.Log((stats.GetNumberOfDocuments() + 1.0) / stats.GetDocFreq());
    }

    /// <summary>
    /// compute the gamma component
    /// </summary>
    protected override double Gamma(BasicStats stats, double freq, double docLen)
    {
        return 0.0;
    }

    protected override Explanation TfExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)Tf(stats, freq, docLen), "tf, term frequency computed as 1 + log(1 + log(freq)) from:", Explanation.Match((float)freq, "freq, number of occurrences of term in the document"));
    }

    protected override Explanation LnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)Ln(stats, freq, docLen), "ln, document length computed as (avgdl + s) / (avgdl + dl * s) from:", Explanation.Match((float)stats.GetAvgFieldLength(), "avgdl, average length of field across all documents"), Explanation.Match((float)docLen, "dl, length of field"));
    }

    protected override Explanation TflnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)Tfln(stats, freq, docLen), "tfln, mixed term frequency and document length, equals to 1");
    }

    protected override Explanation IdfExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)Idf(stats, freq, docLen), "idf, inverted document frequency computed as log((N + 1) / n) from:", Explanation.Match((float)stats.GetNumberOfDocuments(), "N, total number of documents with field"), Explanation.Match((float)stats.GetDocFreq(), "n, number of documents containing term"));
    }
}

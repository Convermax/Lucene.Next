using Org.Apache.Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Similarities;
public class AxiomaticF2EXP : Axiomatic
{
    /// <summary>
    /// Constructor setting s and k, letting queryLen to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "k">hyperparam for the primitive weighting function</param>
    public AxiomaticF2EXP(float s, float k) : base(s, 1, k)
    {
    }

    /// <summary>
    /// Constructor setting s only, letting k and queryLen to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    public AxiomaticF2EXP(float s) : this(s, 0.35F)
    {
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public AxiomaticF2EXP() : base()
    {
    }

    public override string ToString()
    {
        return "F2EXP";
    }

    /// <summary>
    /// compute the term frequency component
    /// </summary>
    protected override double Tf(BasicStats stats, double freq, double docLen)
    {
        return 1.0;
    }

    /// <summary>
    /// compute the document length component
    /// </summary>
    protected override double Ln(BasicStats stats, double freq, double docLen)
    {
        return 1.0;
    }

    /// <summary>
    /// compute the mixed term frequency and document length component
    /// </summary>
    protected override double Tfln(BasicStats stats, double freq, double docLen)
    {
        return freq / (freq + this.s + this.s * docLen / stats.GetAvgFieldLength());
    }

    /// <summary>
    /// compute the inverted document frequency component
    /// </summary>
    protected override double Idf(BasicStats stats, double freq, double docLen)
    {
        return Math.Pow((stats.GetNumberOfDocuments() + 1.0) / stats.GetDocFreq(), this.k);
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
        return Explanation.Match((float)(Tf(stats, freq, docLen)), "tf, term frequency, equals to 1");
    }

    protected override Explanation LnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Ln(stats, freq, docLen)), "ln, document length, equals to 1");
    }

    protected override Explanation TflnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Tfln(stats, freq, docLen)), "tfln, mixed term frequency and document length, " + "computed as freq / (freq + s + s * dl / avgdl) from:", Explanation.Match((float)(freq), "freq, number of occurrences of term in the document"), Explanation.Match((float)(docLen), "dl, length of field"), Explanation.Match((float)(stats.GetAvgFieldLength()), "avgdl, average length of field across all documents"));
    }

    protected override Explanation IdfExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Idf(stats, freq, docLen)), "idf, inverted document frequency computed as " + "Math.pow((N + 1) / n, k) from:", Explanation.Match((float)(stats.GetNumberOfDocuments()), "N, total number of documents with field"), Explanation.Match((float)(stats.GetDocFreq()), "n, number of documents containing term"));
    }
}
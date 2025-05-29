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
public class AxiomaticF1EXP : Axiomatic
{
    /// <summary>
    /// Constructor setting s and k, letting queryLen to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "k">hyperparam for the primitive weighting function</param>
    public AxiomaticF1EXP(float s, float k) : base(s, 1, k)
    {
    }

    /// <summary>
    /// Constructor setting s only, letting k and queryLen to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    public AxiomaticF1EXP(float s) : this(s, 0.35F)
    {
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public AxiomaticF1EXP() : base()
    {
    }

    public override string ToString()
    {
        return "F1EXP";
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
        return Explanation.Match((float)(Tf(stats, freq, docLen)), "tf, term frequency computed as 1 + log(1 + log(freq)) from:", Explanation.Match((float)(freq), "freq, number of occurrences of term in the document"));
    }

    protected override Explanation LnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Ln(stats, freq, docLen)), "ln, document length computed as (avgdl + s) / (avgdl + dl * s) from:", Explanation.Match((float)(stats.GetAvgFieldLength()), "avgdl, average length of field across all documents"), Explanation.Match((float)(docLen), "dl, length of field"));
    }

    protected override Explanation TflnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Tfln(stats, freq, docLen)), "tfln, mixed term frequency and document length, equals to 1");
    }

    protected override Explanation IdfExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Idf(stats, freq, docLen)), "idf, inverted document frequency computed as " + "Math.pow((N + 1) / n, k) from:", Explanation.Match((float)(stats.GetNumberOfDocuments()), "N, total number of documents with field"), Explanation.Match((float)(stats.GetDocFreq()), "n, number of documents containing term"));
    }
}
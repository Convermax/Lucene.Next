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
public class AxiomaticF3EXP : Axiomatic
{
    /// <summary>
    /// Constructor setting all Axiomatic hyperparameters
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "queryLen">the query length</param>
    /// <param name = "k">hyperparam for the primitive weighting function</param>
    public AxiomaticF3EXP(float s, int queryLen, float k) : base(s, queryLen, k)
    {
    }

    /// <summary>
    /// Constructor setting s and queryLen, letting k to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "queryLen">the query length</param>
    public AxiomaticF3EXP(float s, int queryLen) : this(s, queryLen, 0.35F)
    {
    }

    public override string ToString()
    {
        return "F3EXP";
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
        return 1.0;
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
        return (docLen - this.queryLen) * this.s * this.queryLen / stats.GetAvgFieldLength();
    }

    protected override Explanation TfExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Tf(stats, freq, docLen)), "tf, term frequency computed as 1 + log(1 + log(freq)) from:", Explanation.Match((float)(freq), "freq, number of occurrences of term in the document"));
    }

    protected override Explanation LnExplain(BasicStats stats, double freq, double docLen)
    {
        return Explanation.Match((float)(Ln(stats, freq, docLen)), "ln, document length, equals to 1");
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
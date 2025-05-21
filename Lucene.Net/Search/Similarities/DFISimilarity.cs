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
public class DFISimilarity : SimilarityBase
{
    private readonly Independence independence;
    /// <summary>
    /// Create DFI with the specified divergence from independence measure and using default
    /// discountOverlaps value
    /// </summary>
    /// <param name = "independenceMeasure">measure of divergence from independence</param>
    public DFISimilarity(Independence independenceMeasure) : this(independenceMeasure, true)
    {
    }

    /// <summary>
    /// Create DFI with the specified parameters
    /// </summary>
    /// <param name = "independenceMeasure">measure of divergence from independence</param>
    /// <param name = "discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    public DFISimilarity(Independence independenceMeasure, bool discountOverlaps) : base(discountOverlaps)
    {
        this.independence = independenceMeasure;
    }

    protected override double Score(BasicStats stats, double freq, double docLen)
    {
        double expected = (stats.GetTotalTermFreq() + 1) * docLen / (stats.GetNumberOfFieldTokens() + 1);
        // if the observed frequency is less than or equal to the expected value, then return zero.
        if (freq <= expected)
            return 0;
        double measure = independence.Score(freq, expected);
        return stats.GetBoost() * Log2(measure + 1);
    }

    /// <summary>
    /// Returns the measure of independence
    /// </summary>
    public virtual Independence GetIndependence()
    {
        return independence;
    }

    protected override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        double expected = (stats.GetTotalTermFreq() + 1) * docLen / (stats.GetNumberOfFieldTokens() + 1);
        if (freq.GetValue().DoubleValue() <= expected)
        {
            return Explanation.Match((float)(0), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), equals to 0");
        }

        Explanation explExpected = Explanation.Match((float)(expected), "expected, computed as (F + 1) * dl / (T + 1) from:", Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all docs"), Explanation.Match((float)(docLen), "dl, length of field"), Explanation.Match(stats.GetNumberOfFieldTokens(), "T, total number of tokens in the field"));
        double measure = independence.Score(freq.GetValue().DoubleValue(), expected);
        Explanation explMeasure = Explanation.Match((float)(measure), "measure, computed as independence.score(freq, expected) from:", freq, explExpected);
        return Explanation.Match((float)(Score(stats, freq.GetValue().DoubleValue(), docLen)), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed as boost * log2(measure + 1) from:", Explanation.Match((float)(stats.GetBoost()), "boost, query boost"), explMeasure);
    }

    public override string ToString()
    {
        return "DFI(" + independence + ")";
    }
}
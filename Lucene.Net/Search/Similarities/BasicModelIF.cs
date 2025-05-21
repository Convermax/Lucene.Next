using static Org.Apache.Lucene.Search.Similarities.SimilarityBase;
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
public class BasicModelIF : BasicModel
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public BasicModelIF()
    {
    }

    public override double Score(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        long N = stats.GetNumberOfDocuments();
        long F = stats.GetTotalTermFreq();
        double A = Log2(1 + (N + 1) / (F + 0.5));
        return A * aeTimes1pTfn * (1 - 1 / (1 + tfn));
    }

    public override Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        return Explanation.Match((float)((Score(stats, tfn, aeTimes1pTfn) * (1 + tfn) / aeTimes1pTfn)), GetType().GetSimpleName() + ", computed as " + "tfn * log2(1 + (N + 1) / (F + 0.5)) from:", Explanation.Match((float)(tfn), "tfn, normalized term frequency"), Explanation.Match(stats.GetNumberOfDocuments(), "N, total number of documents with field"), Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all documents"));
    }

    public override string ToString()
    {
        return "I(F)";
    }
}
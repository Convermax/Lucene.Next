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
public class AfterEffectB : AfterEffect
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public AfterEffectB()
    {
    }

    public override double ScoreTimes1pTfn(BasicStats stats)
    {
        long F = stats.GetTotalTermFreq() + 1;
        long n = stats.GetDocFreq() + 1;
        return (F + 1.0) / n;
    }

    public override Explanation Explain(BasicStats stats, double tfn)
    {
        return Explanation.Match((float)((ScoreTimes1pTfn(stats) / (1 + tfn))), GetType().GetSimpleName() + ", computed as (F + 1) / (n * (tfn + 1)) from:", Explanation.Match((float)(tfn), "tfn, normalized term frequency"), Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all documents + 1"), Explanation.Match(stats.GetDocFreq(), "n, number of documents containing term + 1"), Explanation.Match((float)(tfn), "tfn, normalized term frequency"));
    }

    public override string ToString()
    {
        return "B";
    }
}
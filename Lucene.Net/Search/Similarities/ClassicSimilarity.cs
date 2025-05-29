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

    public override Explanation IdfExplain(CollectionStatistics collectionStats, TermStatistics termStats)
    {
        long df = termStats.DocFreq();
        long docCount = collectionStats.DocCount();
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
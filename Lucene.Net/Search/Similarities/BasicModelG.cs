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
public class BasicModelG : BasicModel
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public BasicModelG()
    {
    }

    public override double Score(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        // just like in BE, approximation only holds true when F << N, so we use lambda = F / (N + F)
        double F = stats.GetTotalTermFreq() + 1;
        double N = stats.GetNumberOfDocuments();
        double lambda = F / (N + F);
        // -log(1 / (lambda + 1)) -> log(lambda + 1)
        double A = Log2(lambda + 1);
        double B = Log2((1 + lambda) / lambda);
        return (B - (B - A) / (1 + tfn)) * aeTimes1pTfn;
    }

    public override Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        double F = stats.GetTotalTermFreq() + 1;
        double N = stats.GetNumberOfDocuments();
        double lambda = F / (N + F);
        Explanation explLambda = Explanation.Match((float)(lambda), "lambda, computed as F / (N + F) from:", Explanation.Match((float)(F), "F, total number of occurrences of term across all docs + 1"), Explanation.Match((float)(N), "N, total number of documents with field"));
        return Explanation.Match((float)((Score(stats, tfn, aeTimes1pTfn) * (1 + tfn) / aeTimes1pTfn)), GetType().GetSimpleName() + ", computed as " + "log2(lambda + 1) + tfn * log2((1 + lambda) / lambda) from:", Explanation.Match((float)(tfn), "tfn, normalized term frequency"), explLambda);
    }

    public override string ToString()
    {
        return "G";
    }
}
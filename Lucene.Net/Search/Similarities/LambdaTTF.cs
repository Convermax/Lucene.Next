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
public class LambdaTTF : Lambda
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public LambdaTTF()
    {
    }

    public override float Lambda(BasicStats stats)
    {
        float lambda = (float)(((stats.GetTotalTermFreq() + 1.0) / (stats.GetNumberOfDocuments() + 1.0)));
        if (lambda == 1)
        {
            // Distribution SPL cannot work with values of lambda that are equal to 1
            lambda = Math.NextUp(lambda);
        }

        return lambda;
    }

    public override Explanation Explain(BasicStats stats)
    {
        return Explanation.Match(Lambda(stats), GetType().GetSimpleName() + ", computed as (F + 1) / (N + 1) from:", Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all documents"), Explanation.Match(stats.GetNumberOfDocuments(), "N, total number of documents with field"));
    }

    public override string ToString()
    {
        return "L";
    }
}
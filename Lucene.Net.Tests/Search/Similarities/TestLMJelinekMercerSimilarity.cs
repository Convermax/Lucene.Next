using Org.Apache.Lucene.Tests.Search.Similarities;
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
public class TestLMJelinekMercerSimilarity : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        // smoothing parameter lambda: (0..1]
        float lambda;
        switch (random.NextInt(3))
        {
            case 0:
                // tiny value
                lambda = float.MinValue;
                break;
            case 1:
                // maximum value
                lambda = 1;
                break;
            default:
                // random value
                lambda = random.NextFloat();
                break;
        }

        return new LMJelinekMercerSimilarity(lambda);
    }
}
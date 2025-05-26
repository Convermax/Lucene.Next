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
public class TestIndriDirichletSimilarity : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        // smoothing parameter mu, unbounded
        float mu;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                mu = 0;
                break;
            case 1:
                // tiny value
                mu = float.MinValue;
                break;
            case 2:
                // maximum value
                // we just limit the test to "reasonable" mu values but don't enforce
                // this anywhere.
                mu = int.MaxValue;
                break;
            default:
                // random value
                mu = int.MaxValue * random.NextFloat();
                break;
        }

        return new IndriDirichletSimilarity(mu);
    }
}
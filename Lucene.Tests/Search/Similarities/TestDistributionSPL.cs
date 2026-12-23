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

namespace Lucene.Search.Similarities;
public class TestDistributionSPL : DistributionTestCase
{
    protected override Distribution GetDistribution()
    {
        return new DistributionSPL();
    }

    /// <summary>
    /// Test that DistributionSPL never returns negative scores, even for extreme inputs.
    /// </summary>
    public virtual void TestNoNegativeScores()
    {
        DistributionSPL dist = new DistributionSPL();
        BasicStats stats = new BasicStats("field", 1.0);
        stats.SetNumberOfDocuments(100);
        stats.SetDocFreq(50);
        stats.SetTotalTermFreq(500);
        stats.SetNumberOfFieldTokens(5000);
        stats.SetAvgFieldLength(50);

        // Test lambda values extremely close to 1, which can cause floating-point
        // rounding artifacts that produce -0.0 without the clamping fix.
        foreach (double lambda in new double[] { 0.99, 0.999, 0.9999, 0.99999, 0.999999, MathUtils.NextDown(1.0), MathUtils.NextUp(1.0), 1.001, 1.01, 1.1 })
        {
            foreach (double tfn in new double[] { 1e-10, 1e-5, 0.1, 1, 10, 1e6, 1e10, 1e15 })
            {
                double score = dist.Score(stats, tfn, lambda);
                AssertTrue("score must be non-negative for lambda=" + JavaText.Format(lambda) + ", tfn=" + JavaText.Format(tfn) + ", but got " + JavaText.Format(score), score >= 0);
            }
        }
    }
}
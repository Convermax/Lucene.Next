using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Tests.Search;
public sealed class AssertingBulkScorer : BulkScorer
{
    public static BulkScorer Wrap(Random random, BulkScorer other, int maxDoc)
    {
        if (other == null || other is AssertingBulkScorer)
        {
            return other;
        }

        return new AssertingBulkScorer(random, other, maxDoc);
    }

    internal readonly Random random;
    internal readonly BulkScorer @in;
    internal readonly int maxDoc;
    internal int max = 0;
    private AssertingBulkScorer(Random random, BulkScorer @in, int maxDoc)
    {
        this.random = random;
        this.@in = @in;
        this.maxDoc = maxDoc;
    }

    public BulkScorer GetIn()
    {
        return @in;
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        if (Asserts.Enabled && !(min >= this.max))
            throw new InvalidOperationException("Scoring backward: min=" + min + " while previous max was max=" + this.max);
        if (Asserts.Enabled && !(min <= max))
            throw new InvalidOperationException("max must be greater than min, got min=" + min + ", and max=" + max);
        this.max = max;
        collector = new AssertingLeafCollector(collector, min, max);
        int next = min;
        do
        {
            int upTo;
            if (random.NextBoolean())
            {
                upTo = max;
            }
            else
            {
                long interval;
                if (random.NextInt(100) <= 5)
                {
                    interval = 1 + random.NextInt(10);
                }
                else
                {
                    interval = 1 + random.NextInt(random.NextBoolean() ? 100 : 5000);
                }

                upTo = checked((int)Math.Min(next + interval, max));
            }

            next = @in.Score(new AssertingLeafCollector(collector, next, upTo), acceptDocs, next, upTo);
        }
        while (next < max);
        if (max >= maxDoc || next >= maxDoc)
        {
            if (Asserts.Enabled && !(next == DocIdSetIterator.NO_MORE_DOCS))
                throw new InvalidOperationException("next==DocIdSetIterator.NO_MORE_DOCS");
            return DocIdSetIterator.NO_MORE_DOCS;
        }
        else
        {
            return RandomNumbers.RandomIntBetween(random, max, next);
        }
    }

    public override string ToString()
    {
        return "AssertingBulkScorer(" + @in + ")";
    }
}
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Search;
internal sealed class AssertingBulkScorer : BulkScorer
{
    public static BulkScorer Wrap(Random random, BulkScorer other, int maxDoc, ScoreMode scoreMode)
    {
        if (other == null || other is AssertingBulkScorer)
        {
            return other;
        }

        return new AssertingBulkScorer(random, other, maxDoc, scoreMode);
    }

    internal readonly Random random;
    internal readonly BulkScorer @in;
    internal readonly int maxDoc;
    internal readonly ScoreMode scoreMode;
    internal int max = 0;
    private AssertingBulkScorer(Random random, BulkScorer @in, int maxDoc, ScoreMode scoreMode)
    {
        this.random = random;
        this.@in = @in;
        this.maxDoc = maxDoc;
        this.scoreMode = scoreMode;
    }

    public BulkScorer GetIn()
    {
        return @in;
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override void Score(LeafCollector collector, Bits acceptDocs)
    {
        collector = new AssertingLeafCollector(collector, 0, PostingsEnum.NO_MORE_DOCS);
        if (random.NextBoolean())
        {
            try
            {
                int next = Score(collector, acceptDocs, 0, PostingsEnum.NO_MORE_DOCS);
            }
            catch (NotSupportedException e)
            {
                @in.Score(collector, acceptDocs);
            }
        }
        else
        {
            @in.Score(collector, acceptDocs);
        }
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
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

                upTo = Math.ToIntExact(Math.Min(next + interval, max));
            }

            next = @in.Score(new AssertingLeafCollector(collector, next, upTo), acceptDocs, next, upTo);
        }
        while (next < max);
        if (max >= maxDoc || next >= maxDoc)
        {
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
using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Intervals;
public class OneTimeIntervalSource : IntervalsSource
{
    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        return new AnonymousIntervalIterator(ctx);
    }

    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        internal int doc = -1;
        internal bool flag;
        internal readonly int maxDoc;
        public override int Start()
        {
            return 0;
        }

        public override int End()
        {
            return 0;
        }

        public override int Gaps()
        {
            return 0;
        }

        /* only returns valid position every first time called per doc */
        public override int NextInterval()
        {
            if (doc != NO_MORE_DOCS)
            {
                if (flag)
                {
                    flag = false;
                    return Start();
                }
                else
                {
                    return NO_MORE_INTERVALS;
                }
            }

            throw new InvalidOperationException("Called with docId == NO_MORE_DOCS");
        }

        public override float MatchCost()
        {
            return 0;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            doc++;
            if (doc >= maxDoc)
            {
                doc = NO_MORE_DOCS;
            }

            flag = true;
            return doc;
        }

        public override int Advance(int target)
        {
            doc = target;
            if (doc >= maxDoc)
            {
                doc = NO_MORE_DOCS;
            }

            flag = true;
            return doc;
        }

        public override long Cost()
        {
            return 0;
        }

        private readonly LeafReaderContext ctx;
        public AnonymousIntervalIterator(LeafReaderContext ctx)
        {
            this.ctx = ctx;
            maxDoc = ctx.Reader().MaxDoc();
        }
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        return new AnonymousIntervalMatchesIterator();
    }

    private sealed class AnonymousIntervalMatchesIterator : IntervalMatchesIterator
    {
        internal bool next = true;
        public int Gaps()
        {
            return 0;
        }

        public int Width()
        {
            return 1;
        }

        public bool Next()
        {
            if (next)
            {
                next = false;
                return true;
            }

            return false;
        }

        public int StartPosition()
        {
            return 0;
        }

        public int EndPosition()
        {
            return 0;
        }

        public int StartOffset()
        {
            return 0;
        }

        public int EndOffset()
        {
            return 0;
        }

        public MatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query GetQuery()
        {
            return null;
        }
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
    }

    public override int MinExtent()
    {
        return 0;
    }

    public override int MaxExtent()
    {
        return int.MaxValue;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.Singleton<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return 0;
    }

    public override bool Equals(object other)
    {
        return false;
    }

    public override string ToString()
    {
        return "";
    }
}
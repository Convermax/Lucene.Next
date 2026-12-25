using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

public class OneTimeIntervalSource : IntervalsSource
{
    public override IntervalIterator GetIntervals(string field, LeafReaderContext ctx)
    {
        return new AnonymousIntervalIterator(ctx);
    }

    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        internal int doc = -1;
        internal bool flag;
        internal readonly int maxDoc;
        public override int Start => 0;

        public override int End => 0;

        public override int Gaps => 0;

        /* only returns valid position every first time called per doc */
        public override int NextInterval()
        {
            if (doc != NoMoreDocs)
            {
                if (flag)
                {
                    flag = false;
                    return Start;
                }
                else
                {
                    return NoMoreIntervals;
                }
            }

            throw new InvalidOperationException("Called with docId == NO_MORE_DOCS");
        }

        public override float MatchCost => 0;

        public override int DocID => doc;

        public override int NextDoc()
        {
            doc++;
            if (doc >= maxDoc)
            {
                doc = NoMoreDocs;
            }

            flag = true;
            return doc;
        }

        public override int Advance(int target)
        {
            doc = target;
            if (doc >= maxDoc)
            {
                doc = NoMoreDocs;
            }

            flag = true;
            return doc;
        }

        public override long Cost => 0;

        public AnonymousIntervalIterator(LeafReaderContext ctx)
        {
            maxDoc = ctx.Reader.MaxDoc;
        }
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        return new AnonymousIntervalMatchesIterator();
    }

    private sealed class AnonymousIntervalMatchesIterator : IIntervalMatchesIterator
    {
        internal bool next = true;
        public int Gaps => 0;

        public int Width => 1;

        public bool Next()
        {
            if (next)
            {
                next = false;
                return true;
            }

            return false;
        }

        public int StartPosition => 0;

        public int EndPosition => 0;

        public int StartOffset => 0;

        public int EndOffset => 0;

        public IMatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query Query => null;
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
    }

    public override int MinExtent => 0;

    public override int MaxExtent => int.MaxValue;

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

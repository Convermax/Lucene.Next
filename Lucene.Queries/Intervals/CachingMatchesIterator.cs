using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Intervals;

internal class CachingMatchesIterator : FilterMatchesIterator, IIntervalMatchesIterator
{
    private int[] posAndOffsets = new int[4 * 4];
    private Query[] matchingQueries = new Query[4];
    private int count = 0;
    internal CachingMatchesIterator(IIntervalMatchesIterator @in) : base(@in)
    {
    }

    internal virtual void Cache()
    {
        count = 0;
        IMatchesIterator mi = @in.GetSubMatches();
        if (mi == null)
        {
            count = 1;
            posAndOffsets[0] = @in.StartPosition();
            posAndOffsets[1] = @in.EndPosition();
            posAndOffsets[2] = @in.StartOffset();
            posAndOffsets[3] = @in.EndOffset();
            matchingQueries[0] = @in.GetQuery();
        }
        else
        {
            while (mi.Next())
            {
                if (count * 4 >= posAndOffsets.Length)
                {
                    posAndOffsets = ArrayUtil.Grow(posAndOffsets, (count + 1) * 4);
                    matchingQueries = ArrayUtil.Grow(matchingQueries, count + 1);
                }

                posAndOffsets[count * 4] = mi.StartPosition();
                posAndOffsets[count * 4 + 1] = mi.EndPosition();
                posAndOffsets[count * 4 + 2] = mi.StartOffset();
                posAndOffsets[count * 4 + 3] = mi.EndOffset();
                matchingQueries[count] = mi.GetQuery();
                count++;
            }
        }
    }

    public override bool Next()
    {
        return @in.Next();
    }

    public override int StartOffset()
    {
        return posAndOffsets[2];
    }

    public override int EndOffset()
    {
        return posAndOffsets[(count - 1) * 4 + 3];
    }

    public override IMatchesIterator GetSubMatches()
    {
        // We always return a submatches, even if there's only a single
        // cached submatch, because this way we can return the correct
        // positions - the positions of the top-level match may have
        // moved on due to minimization
        return new AnonymousMatchesIterator(this);
    }

    private sealed class AnonymousMatchesIterator : IMatchesIterator
    {
        internal int upto = -1;
        public bool Next()
        {
            upto++;
            return upto < this.pclass.count;
        }

        public int StartPosition()
        {
            return this.pclass.posAndOffsets[upto * 4];
        }

        public int EndPosition()
        {
            return this.pclass.posAndOffsets[upto * 4 + 1];
        }

        public int StartOffset()
        {
            return this.pclass.posAndOffsets[upto * 4 + 2];
        }

        public int EndOffset()
        {
            return this.pclass.posAndOffsets[upto * 4 + 3];
        }

        public IMatchesIterator GetSubMatches()
        {
            return null;
        }

        public Query GetQuery()
        {
            return this.pclass.matchingQueries[upto];
        }

        private readonly CachingMatchesIterator pclass;
        public AnonymousMatchesIterator(CachingMatchesIterator pclass)
        {
            this.pclass = pclass;
        }
    }

    public override Query GetQuery()
    {
        return matchingQueries[0];
    }

    public virtual int Gaps()
    {
        return ((IIntervalMatchesIterator)@in).Gaps();
    }

    public virtual int Width()
    {
        return ((IIntervalMatchesIterator)@in).Width();
    }
}

using Lucene.Search;

namespace Lucene.Queries.Spans;

internal sealed class JustCompileSearchSpans
{
    private static readonly string UnsupportedMsg = "unsupported: used for back-compat testing only !";
    internal sealed class JustCompileSpans : Spans
    {
        public override int DocID()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int NextDoc()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int StartPosition()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int EndPosition()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int Width()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override void Collect(ISpanCollector collector)
        {
        }

        public override int NextStartPosition()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override long Cost()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override float PositionsCost()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }

    internal sealed class JustCompileSpanQuery : SpanQuery
    {
        public override string GetField()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override void Visit(QueryVisitor visitor)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override string ToString(string field)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override bool Equals(Query o)
        {
            throw new NotSupportedException(UnsupportedMsg);
        }

        public override int GetHashCode()
        {
            throw new NotSupportedException(UnsupportedMsg);
        }
    }
}

using Lucene.Search;

namespace Lucene.Queries.Spans;

internal sealed class JustCompileSearchSpans
{
    private static readonly string UNSUPPORTED_MSG = "unsupported: used for back-compat testing only !";
    internal sealed class JustCompileSpans : Spans
    {
        public override int DocID()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int NextDoc()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int StartPosition()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int EndPosition()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int Width()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override void Collect(ISpanCollector collector)
        {
        }

        public override int NextStartPosition()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override long Cost()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override float PositionsCost()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }

    internal sealed class JustCompileSpanQuery : SpanQuery
    {
        public override string GetField()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override void Visit(QueryVisitor visitor)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override string ToString(string field)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override bool Equals(Query o)
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }

        public override int GetHashCode()
        {
            throw new NotSupportedException(UNSUPPORTED_MSG);
        }
    }
}

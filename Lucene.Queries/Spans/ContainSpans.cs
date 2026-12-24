using J2N;

namespace Lucene.Queries.Spans;

internal abstract class ContainSpans : ConjunctionSpans
{
    internal Spans sourceSpans;
    internal Spans bigSpans;
    internal Spans littleSpans;
    internal ContainSpans(Spans bigSpans, Spans littleSpans, Spans sourceSpans) : base(DummyArrays.AsList(bigSpans, littleSpans))
    {
        this.bigSpans = Objects.RequireNonNull(bigSpans);
        this.littleSpans = Objects.RequireNonNull(littleSpans);
        this.sourceSpans = Objects.RequireNonNull(sourceSpans);
    }

    public override int StartPosition()
    {
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : sourceSpans.StartPosition();
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : sourceSpans.EndPosition();
    }

    public override int Width()
    {
        return sourceSpans.Width();
    }

    public override void Collect(SpanCollector collector)
    {
        bigSpans.Collect(collector);
        littleSpans.Collect(collector);
    }
}

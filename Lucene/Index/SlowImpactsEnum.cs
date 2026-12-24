using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

public sealed class SlowImpactsEnum : ImpactsEnum
{
    private readonly PostingsEnum @delegate;
    /// <summary>
    /// Wrap the given {@link PostingsEnum}.
    /// </summary>
    public SlowImpactsEnum(PostingsEnum @delegate)
    {
        this.@delegate = @delegate;
    }

    public override int NextDoc()
    {
        return @delegate.NextDoc();
    }

    public override int DocID()
    {
        return @delegate.DocID();
    }

    public override long Cost()
    {
        return @delegate.Cost();
    }

    public override int Advance(int target)
    {
        return @delegate.Advance(target);
    }

    public override int StartOffset()
    {
        return @delegate.StartOffset();
    }

    public override int NextPosition()
    {
        return @delegate.NextPosition();
    }

    public override BytesRef GetPayload()
    {
        return @delegate.GetPayload();
    }

    public override int Freq()
    {
        return @delegate.Freq();
    }

    public override int EndOffset()
    {
        return @delegate.EndOffset();
    }

    public override void AdvanceShallow(int target)
    {
    }

    public override Impacts GetImpacts()
    {
        return new AnonymousImpacts();
    }

    private sealed class AnonymousImpacts : Impacts
    {
        private readonly FreqAndNormBuffer impacts = new FreqAndNormBuffer();
        internal AnonymousImpacts()
        {
            impacts.GrowNoCopy(1);
        }

        public override int NumLevels()
        {
            return 1;
        }

        public override int GetDocIdUpTo(int level)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            impacts.freqs[0] = int.MaxValue;
            impacts.norms[0] = 1L;
            impacts.size = 1;
            return impacts;
        }
    }
}

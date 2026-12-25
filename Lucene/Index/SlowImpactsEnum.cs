using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <see cref="ImpactsEnum"/> that doesn't index impacts but implements the API in a legal way. This is
/// typically used for short postings that do not need skipping.
/// </summary>
public sealed class SlowImpactsEnum : ImpactsEnum
{
    private readonly PostingsEnum @delegate;
    /// <summary>
    /// Wrap the given <see cref="PostingsEnum"/>.
    /// </summary>
    public SlowImpactsEnum(PostingsEnum @delegate)
    {
        this.@delegate = @delegate;
    }

    public override int NextDoc()
    {
        return @delegate.NextDoc();
    }

    public override int DocID => @delegate.DocID;

    public override long Cost => @delegate.Cost;

    public override int Advance(int target)
    {
        return @delegate.Advance(target);
    }

    public override int StartOffset => @delegate.StartOffset;

    public override int NextPosition()
    {
        return @delegate.NextPosition();
    }

    public override BytesRef GetPayload()
    {
        return @delegate.GetPayload();
    }

    public override int Freq => @delegate.Freq;

    public override int EndOffset => @delegate.EndOffset;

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

        public override int NumLevels => 1;

        public override int GetDocIdUpTo(int level)
        {
            return DocIdSetIterator.NoMoreDocs;
        }

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            impacts.Freqs[0] = int.MaxValue;
            impacts.Norms[0] = 1L;
            impacts.Size = 1;
            return impacts;
        }
    }
}

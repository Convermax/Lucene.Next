using Lucene.Util;

namespace Lucene.Search.Comparators;

internal sealed class UpdateableDocIdSetIterator : AbstractDocIdSetIterator
{
    private DocIdSetIterator @in = DocIdSetIterator.Empty();
    /// <summary>
    /// Update the wrapped <see cref="Lucene.Search.DocIdSetIterator"/>. It doesn't need to be positioned on the same doc
    /// ID as this iterator.
    /// </summary>
    internal void Update(DocIdSetIterator iterator)
    {
        this.@in = Objects.RequireNonNull(iterator);
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        int curDoc = @in.DocID;
        if (curDoc < target)
        {
            curDoc = @in.Advance(target);
        }

        return this.doc = curDoc;
    }

    public override long Cost => @in.Cost;

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        // #update may have been just called
        if (@in.DocID < doc)
        {
            @in.Advance(doc);
        }

        @in.IntoBitSet(upTo, bitSet, offset);
        doc = @in.DocID;
    }

    public override int DocIDRunEnd
    {
        get
        {
            // #update may have been just called
            if (@in.DocID < doc)
            {
                @in.Advance(doc);
            }

            if (@in.DocID == doc)
            {
                return @in.DocIDRunEnd;
            }
            else
            {
                return base.DocIDRunEnd;
            }
        }
    }
}

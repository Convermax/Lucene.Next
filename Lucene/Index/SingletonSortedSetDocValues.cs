using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Exposes multi-valued iterator view over a single-valued iterator.
/// </para>
/// <para>
/// This can be used if you want to have one multi-valued implementation that works for single or
/// multi-valued types.
/// </para>
/// </summary>
internal sealed class SingletonSortedSetDocValues : SortedSetDocValues
{
    private readonly SortedDocValues @in;
    private long ord;
    /// <summary>
    /// Creates a multi-valued view over the provided SortedDocValues
    /// </summary>
    public SingletonSortedSetDocValues(SortedDocValues @in)
    {
        if (@in.DocID != -1)
        {
            throw new InvalidOperationException("iterator has already been used: docID=" + @in.DocID);
        }

        this.@in = @in;
    }

    /// <summary>
    /// Return the wrapped <see cref="SortedDocValues"/>
    /// </summary>
    public SortedDocValues SortedDocValues
    {
        get
        {
            if (@in.DocID != -1)
            {
                throw new InvalidOperationException("iterator has already been used: docID=" + @in.DocID);
            }

            return @in;
        }
    }

    public override int DocID => @in.DocID;

    public override long NextOrd()
    {
        return ord;
    }

    public override int DocValueCount => 1;

    public override int NextDoc()
    {
        int docID = @in.NextDoc();
        if (docID != NoMoreDocs)
        {
            ord = @in.OrdValue;
        }

        return docID;
    }

    public override int Advance(int target)
    {
        int docID = @in.Advance(target);
        if (docID != NoMoreDocs)
        {
            ord = @in.OrdValue;
        }

        return docID;
    }

    public override bool AdvanceExact(int target)
    {
        if (@in.AdvanceExact(target))
        {
            ord = @in.OrdValue;
            return true;
        }

        return false;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        @in.IntoBitSet(upTo, bitSet, offset);
    }

    public override int DocIDRunEnd => @in.DocIDRunEnd;

    public override BytesRef LookupOrd(long ord)
    {
        // cast is ok: single-valued cannot exceed int.MaxValue
        return @in.LookupOrd((int)ord);
    }

    public override long ValueCount => @in.ValueCount;

    public override long LookupTerm(BytesRef key)
    {
        return @in.LookupTerm(key);
    }

    public override TermsEnum GetTermsEnum()
    {
        return @in.GetTermsEnum();
    }

    public override long Cost => @in.Cost;
}

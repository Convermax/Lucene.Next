using Lucene.Codecs;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Norms restricted to <c>[start, end)</c> rather than merely masked.
/// </para>
/// <para>
/// Masking is enough for correctness but not for cost: merging a field's norms walks the column
/// with <c>NumericDocValues.NextDoc()</c> and drops whatever the document map sends to <c>-1</c>,
/// having already read it. Each output of a partitioned merge would therefore read the whole column,
/// and k outputs would read it k times. Seeking to the range instead makes the outputs together read
/// it once.
/// </para>
/// </summary>
internal sealed class DocRangeNormsProducer : NormsProducer
{
    private readonly NormsProducer @in;
    private readonly int start;
    private readonly int end;

    internal DocRangeNormsProducer(NormsProducer @in, int start, int end)
    {
        this.@in = @in;
        this.start = start;
        this.end = end;
    }

    public override NumericDocValues GetNorms(FieldInfo field)
    {
        NumericDocValues values = @in.GetNorms(field);
        return new AnonymousFilterNumericDocValues(this, values);
    }

    private sealed class AnonymousFilterNumericDocValues(DocRangeNormsProducer pclass, NumericDocValues values) : FilterNumericDocValues(values)
    {
        private int doc = -1;

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            // advanceExact() may have left the cursor past the range without moving the values it
            // wraps, so stop here rather than stepping an iterator that is still behind us.
            if (doc >= pclass.end)
            {
                return doc = DocValuesIterator.NO_MORE_DOCS;
            }
            // The first call seeks to the range; the rest walk inside it.
            return doc = Clamp(doc < pclass.start ? values.Advance(pclass.start) : values.NextDoc());
        }

        public override int Advance(int target)
        {
            return doc = Clamp(values.Advance(Math.Max(target, pclass.start)));
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return target >= pclass.start && target < pclass.end && values.AdvanceExact(target);
        }

        private int Clamp(int d)
        {
            return d >= pclass.end ? NumericDocValues.NO_MORE_DOCS : d;
        }
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        @in.CheckIntegrity(merge);
    }

    public override void Dispose()
    {
        // The wrapped producer is owned by the reader this narrows, not by the narrowing.
    }
}

using Lucene.Index;

namespace Lucene.Search.Join;

internal abstract class DocValuesTermsCollector<Dv> : SimpleCollector
{
    protected Dv docValues;
    private readonly Func<LeafReader, Dv> docValuesCall;

    public DocValuesTermsCollector(Func<LeafReader, Dv> docValuesCall)
    {
        this.docValuesCall = docValuesCall;
    }

    protected sealed override void DoSetNextReader(LeafReaderContext context)
    {
        docValues = docValuesCall(context.Reader);
    }

    internal static Func<LeafReader, SortedDocValues> SortedDocValues(string field)
    {
        return ctx => DocValues.GetSorted(ctx, field);
    }

    internal static Func<LeafReader, SortedSetDocValues> SortedSetDocValues(string field)
    {
        return ctx => DocValues.GetSortedSet(ctx, field);
    }
}

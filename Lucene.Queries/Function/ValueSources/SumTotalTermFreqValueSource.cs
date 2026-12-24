using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>SumTotalTermFreqValueSource</c> returns the number of tokens. (sum of term freqs across
/// all documents, across all terms).
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class SumTotalTermFreqValueSource : ValueSource
{
    protected readonly string indexedField;
    public SumTotalTermFreqValueSource(string indexedField)
    {
        this.indexedField = indexedField;
    }

    public virtual string Name()
    {
        return "sumtotaltermfreq";
    }

    public override string Description()
    {
        return Name() + '(' + indexedField + ')';
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return (FunctionValues)context[this];
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        long sumTotalTermFreq = 0;
        foreach (LeafReaderContext readerContext in searcher.GetTopReaderContext().Leaves())
        {
            Terms terms = Terms.GetTerms(readerContext.Reader(), indexedField);
            long v = terms.GetSumTotalTermFreq();
            if (Asserts.Enabled && !(v != -1))
                throw new InvalidOperationException("v!=-1");
            sumTotalTermFreq += v;
        }

        long ttf = sumTotalTermFreq;
        context.Put(this, new AnonymousLongDocValues(this, ttf));
    }

    private sealed class AnonymousLongDocValues : LongDocValues
    {
        private readonly long ttf;

        public AnonymousLongDocValues(ValueSource vs, long ttf) : base(vs)
        {
            this.ttf = ttf;
        }

        public override long LongVal(int doc)
        {
            return ttf;
        }
    }

    public override int GetHashCode()
    {
        return GetType().GetHashCode() + indexedField.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        SumTotalTermFreqValueSource other = (SumTotalTermFreqValueSource)o;
        return this.indexedField.Equals(other.indexedField);
    }
}

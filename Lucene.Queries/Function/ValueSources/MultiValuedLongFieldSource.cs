using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Obtains long field values from <c>Lucene.Index.LeafReader.GetSortedNumericDocValues</c> and using a <c>Lucene.Search.SortedNumericSelector</c> it gives a single-valued ValueSource view of a
/// field.
/// </summary>
public class MultiValuedLongFieldSource : LongFieldSource
{
    protected readonly SortedNumericSelector.Type selector;
    private readonly long? missingValue;
    public MultiValuedLongFieldSource(string field, SortedNumericSelector.Type selector) : this(field, selector, null)
    {
    }

    public MultiValuedLongFieldSource(string field, SortedNumericSelector.Type selector, long? missingValue) : base(field)
    {
        this.selector = selector;
        this.missingValue = missingValue;
        Objects.RequireNonNull(field, "Field is required to create a MultiValuedLongFieldSource");
        Objects.RequireNonNull(selector, "SortedNumericSelector is required to create a MultiValuedLongFieldSource");
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortedNumericSortField(field, SortField.Type.LONG, reverse, selector, missingValue);
    }

    public override string Description()
    {
        return "long(" + field + ',' + selector.Name() + ')';
    }

    protected override NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        SortedNumericDocValues sortedDv = Index.DocValues.GetSortedNumeric(readerContext.Reader(), field);
        return SortedNumericSelector.Wrap(sortedDv, selector, SortField.Type.LONG);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(MultiValuedLongFieldSource))
            return false;
        MultiValuedLongFieldSource other = (MultiValuedLongFieldSource)o;
        if (this.selector != other.selector)
            return false;
        return this.field.Equals(other.field);
    }

    public override int GetHashCode()
    {
        int h = base.GetHashCode();
        h += selector.GetHashCode();
        return h;
    }
}

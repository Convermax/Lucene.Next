using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <para>
/// Retrieves <see cref="Lucene.Queries.Function.FunctionValues"/> instances for multi-valued string based fields.
/// </para>
/// <para>
/// A SortedSetDocValues contains multiple values for a field, so this technique "selects" a value
/// as the representative value for the document.
/// </para>
/// </summary>
/// <seealso cref="SortedSetSelector"/>
public class SortedSetFieldSource : FieldCacheSource
{
    protected readonly SortedSetSelector.Type selector;
    public SortedSetFieldSource(string field) : this(field, SortedSetSelector.Type.Min)
    {
    }

    public SortedSetFieldSource(string field, SortedSetSelector.Type selector) : base(field)
    {
        this.selector = selector;
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortedSetSortField(this.field, reverse, this.selector);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        SortedSetDocValues sortedSet = Index.DocValues.GetSortedSet(readerContext.Reader(), field);
        SortedDocValues view = SortedSetSelector.Wrap(sortedSet, selector);
        return new AnonymousDocTermsIndexDocValues(this, view);
    }

    private sealed class AnonymousDocTermsIndexDocValues : DocTermsIndexDocValues
    {
        public AnonymousDocTermsIndexDocValues(ValueSource vs, SortedDocValues termsIndex) : base(vs, termsIndex)
        {
        }

        protected override string ToTerm(string readableValue)
        {
            return readableValue;
        }

        public override object ObjectVal(int doc)
        {
            return StrVal(doc);
        }
    }

    public override string Description()
    {
        return "sortedset(" + field + ",selector=" + selector.Name() + ')';
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + selector.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (GetType() != obj.GetType())
            return false;
        SortedSetFieldSource other = (SortedSetFieldSource)obj;
        if (selector != other.selector)
            return false;
        return true;
    }
}

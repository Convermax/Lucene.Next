using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Obtains double field values from <c>Lucene.Index.LeafReader.GetNumericDocValues</c>
/// and makes those values available as other numeric types, casting as needed.
/// </summary>
public class DoubleFieldSource : FieldCacheSource
{
    public DoubleFieldSource(string field) : base(field)
    {
    }

    public override string Description()
    {
        return "double(" + field + ')';
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortField(field, SortField.Type.DOUBLE, reverse);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = GetNumericDocValues(context, readerContext);
        return new AnonymousDoubleDocValues(this, arr);
    }

    private sealed class AnonymousDoubleDocValues : DoubleDocValues
    {
        internal int lastDocID;
        public override double DoubleVal(int doc)
        {
            if (Exists(doc))
            {
                return BitConverter.Int64BitsToDouble(arr.LongValue());
            }
            else
            {
                return 0.0;
            }
        }

        public override bool Exists(int doc)
        {
            if (doc < lastDocID)
            {
                throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
            }

            lastDocID = doc;
            int curDocID = arr.DocID();
            if (doc > curDocID)
            {
                curDocID = arr.Advance(doc);
            }

            return doc == curDocID;
        }

        private readonly NumericDocValues arr;
        public AnonymousDoubleDocValues(ValueSource vs, NumericDocValues arr) : base(vs)
        {
            this.arr = arr;
        }
    }

    protected virtual NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return Index.DocValues.GetNumeric(readerContext.Reader(), field);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(DoubleFieldSource))
            return false;
        DoubleFieldSource other = (DoubleFieldSource)o;
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        int h = typeof(double).GetHashCode();
        h += base.GetHashCode();
        return h;
    }
}

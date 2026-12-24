using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Obtains float field values from <c>Lucene.Index.LeafReader.GetNumericDocValues</c>
/// and makes those values available as other numeric types, casting as needed.
/// </summary>
public class FloatFieldSource : FieldCacheSource
{
    public FloatFieldSource(string field) : base(field)
    {
    }

    public override string Description()
    {
        return "float(" + field + ')';
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortField(field, SortField.Type.FLOAT, reverse);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = GetNumericDocValues(context, readerContext);
        return new AnonymousFloatDocValues(this, arr);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        internal int lastDocID;
        public override float FloatVal(int doc)
        {
            if (Exists(doc))
            {
                return FloatUtils.IntBitsToFloat((int)arr.LongValue());
            }
            else
            {
                return 0F;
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
        public AnonymousFloatDocValues(ValueSource vs, NumericDocValues arr) : base(vs)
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
        if (o.GetType() != typeof(FloatFieldSource))
            return false;
        FloatFieldSource other = (FloatFieldSource)o;
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        int h = typeof(float).GetHashCode();
        h += base.GetHashCode();
        return h;
    }
}

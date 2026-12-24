using System.Globalization;
using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Obtains long field values from <c>Lucene.Index.LeafReader.GetNumericDocValues</c> and
/// makes those values available as other numeric types, casting as needed.
/// </summary>
public class LongFieldSource : FieldCacheSource
{
    public LongFieldSource(string field) : base(field)
    {
    }

    public override string Description()
    {
        return "long(" + field + ')';
    }

    public virtual long ExternalToLong(string extVal)
    {
        return long.Parse(extVal, CultureInfo.InvariantCulture);
    }

    public virtual object LongToObject(long val)
    {
        return val;
    }

    public virtual string LongToString(long val)
    {
        return LongToObject(val).ToString();
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortField(field, SortField.Type.LONG, reverse);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = GetNumericDocValues(context, readerContext);
        return new AnonymousLongDocValues(this, this, arr);
    }

    private sealed class AnonymousLongDocValues : LongDocValues
    {
        internal int lastDocID;
        public override long LongVal(int doc)
        {
            if (Exists(doc))
            {
                return arr.LongValue();
            }
            else
            {
                return 0;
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

        public override object ObjectVal(int doc)
        {
            if (Exists(doc))
            {
                long value = LongVal(doc);
                return this.pclass.LongToObject(value);
            }
            else
            {
                return null;
            }
        }

        public override string StrVal(int doc)
        {
            if (Exists(doc))
            {
                long value = LongVal(doc);
                return this.pclass.LongToString(value);
            }
            else
            {
                return null;
            }
        }

        protected override long ExternalToLong(string extVal)
        {
            return this.pclass.ExternalToLong(extVal);
        }

        private readonly LongFieldSource pclass;
        private readonly NumericDocValues arr;
        public AnonymousLongDocValues(ValueSource vs, LongFieldSource pclass, NumericDocValues arr) : base(vs)
        {
            this.pclass = pclass;
            this.arr = arr;
        }
    }

    protected virtual NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return Index.DocValues.GetNumeric(readerContext.Reader(), field);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != this.GetType())
            return false;
        LongFieldSource other = (LongFieldSource)o;
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        int h = GetType().GetHashCode();
        h += base.GetHashCode();
        return h;
    }
}

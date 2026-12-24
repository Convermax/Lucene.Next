using System.Globalization;
using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>DocFreqValueSource</c> returns the number of documents containing the term.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class DocFreqValueSource : ValueSource
{
    protected readonly string field;
    protected readonly string indexedField;
    protected readonly string val;
    protected readonly BytesRef indexedBytes;
    public DocFreqValueSource(string field, string val, string indexedField, BytesRef indexedBytes)
    {
        this.field = field;
        this.val = val;
        this.indexedField = indexedField;
        this.indexedBytes = indexedBytes;
    }

    public virtual string Name()
    {
        return "docfreq";
    }

    public override string Description()
    {
        return Name() + '(' + field + ',' + val + ')';
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)context["searcher"];
        int docfreq = searcher.GetIndexReader().DocFreq(new Term(indexedField, indexedBytes));
        return new ConstIntDocValues(docfreq, this);
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        context.Put("searcher", searcher);
    }

    public override int GetHashCode()
    {
        return GetType().GetHashCode() + indexedField.GetHashCode() * 29 + indexedBytes.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        DocFreqValueSource other = (DocFreqValueSource)o;
        return this.indexedField.Equals(other.indexedField) && this.indexedBytes.Equals(other.indexedBytes);
    }

    internal class ConstIntDocValues : IntDocValues
    {
        internal readonly int ival;
        internal readonly float fval;
        internal readonly double dval;
        internal readonly long lval;
        internal readonly string sval;
        internal readonly ValueSource parent;
        internal ConstIntDocValues(int val, ValueSource parent) : base(parent)
        {
            ival = val;
            fval = val;
            dval = val;
            lval = val;
            sval = Convert.ToString(val, CultureInfo.InvariantCulture);
            this.parent = parent;
        }

        public override float FloatVal(int doc)
        {
            return fval;
        }

        public override int IntVal(int doc)
        {
            return ival;
        }

        public override long LongVal(int doc)
        {
            return lval;
        }

        public override double DoubleVal(int doc)
        {
            return dval;
        }

        public override string StrVal(int doc)
        {
            return sval;
        }

        public override string ToString(int doc)
        {
            return parent.Description() + '=' + sval;
        }
    }

    internal class ConstDoubleDocValues : DoubleDocValues
    {
        internal readonly int ival;
        internal readonly float fval;
        internal readonly double dval;
        internal readonly long lval;
        internal readonly string sval;
        internal readonly ValueSource parent;
        internal ConstDoubleDocValues(double val, ValueSource parent) : base(parent)
        {
            ival = (int)val;
            fval = (float)val;
            dval = val;
            lval = (long)val;
            sval = Convert.ToString(val, CultureInfo.InvariantCulture);
            this.parent = parent;
        }

        public override float FloatVal(int doc)
        {
            return fval;
        }

        public override int IntVal(int doc)
        {
            return ival;
        }

        public override long LongVal(int doc)
        {
            return lval;
        }

        public override double DoubleVal(int doc)
        {
            return dval;
        }

        public override string StrVal(int doc)
        {
            return sval;
        }

        public override string ToString(int doc)
        {
            return parent.Description() + '=' + sval;
        }
    }
}
